using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Yaar.Core.Transfer;

namespace Yaar.Core.Tests;

/// <summary>The encrypted file of the settings export (change add-settings-transfer, design D1 to D4).</summary>
public sealed class SettingsFileTests
{
    private const string Password = "synthetic password 1";
    private static readonly DateTimeOffset _now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly byte[] _content = Encoding.UTF8.GetBytes("""{"projects":[{"name":"demo"}]}""");

    private static byte[] File(DateTimeOffset? expires = null, string password = Password) =>
        SettingsFile.Write(_content, password, _now, expires ?? _now + SettingsFile.Validity);

    private static SettingsFileProblem Problem(byte[] file, string password = Password, DateTimeOffset? now = null) =>
        Assert.Throws<SettingsFileException>(() => SettingsFile.Read(file, password, now ?? _now)).Problem;

    [Fact]
    public void Round_trip()
    {
        var file = File();

        Assert.Equal(_content, SettingsFile.Read(file, Password, _now));
        Assert.Equal(new SettingsFileHeader(_now, _now.AddHours(24)), SettingsFile.Check(file, _now));
        Assert.DoesNotContain("demo", Encoding.UTF8.GetString(file), StringComparison.Ordinal);
    }

    [Fact]
    public void Same_password_gives_different_files() => Assert.NotEqual(File(), File());

    [Fact]
    public void Password_is_checked_and_normalised()
    {
        Assert.Throws<ArgumentException>(() => File(password: "too short 1"));
        var file = File(password: "Schlu\u0308ssel fu\u0308r YAAR");
        Assert.Equal(_content, SettingsFile.Read(file, "Schl\u00fcssel f\u00fcr YAAR", _now));
        Assert.Equal(SettingsFileProblem.WrongPasswordOrDamaged, Problem(file, "Schlussel fur YAAR"));
    }

    [Fact]
    public void New_passwords_are_long_and_differ()
    {
        var password = SettingsFile.NewPassword();
        Assert.Equal(20, password.Length);
        Assert.NotEqual(password, SettingsFile.NewPassword());
        Assert.DoesNotContain(password, c => "0O1lI".Contains(c, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(20)] // salt
    [InlineData(32)] // nonce
    [InlineData(43)] // time of export
    [InlineData(60)] // content
    [InlineData(-1)] // tag
    public void One_changed_byte_is_found(int at)
    {
        var file = File();
        file[at < 0 ? file.Length + at : at] ^= 1;
        Assert.Equal(SettingsFileProblem.WrongPasswordOrDamaged, Problem(file));
    }

    [Fact]
    public void A_later_expiry_written_into_the_header_does_not_help()
    {
        var file = File();
        BinaryPrimitives.WriteInt64LittleEndian(file.AsSpan(50), _now.AddDays(30).ToUnixTimeSeconds());

        Assert.Equal(_now.AddDays(30), SettingsFile.Check(file, _now.AddDays(2)).Expires);
        Assert.Equal(SettingsFileProblem.WrongPasswordOrDamaged, Problem(file, now: _now.AddDays(2)));
    }

    [Fact]
    public void Other_cut_and_newer_files_are_refused_before_the_password()
    {
        var file = File();
        Assert.Equal(SettingsFileProblem.NotASettingsFile, Problem([]));
        Assert.Equal(SettingsFileProblem.NotASettingsFile, Problem(Encoding.UTF8.GetBytes(new string('x', 200))));
        Assert.Equal(SettingsFileProblem.NotASettingsFile, Problem(file[..40]));
        Assert.Equal(SettingsFileProblem.WrongPasswordOrDamaged, Problem(file[..^1]));
        Assert.Equal(SettingsFileProblem.NotAllowed, Problem([.. file, .. new byte[SettingsFile.MaxFileSize]]));
        file[8] = 3;
        Assert.Equal(SettingsFileProblem.NewerVersion, Problem(file));
    }

    [Theory]
    [InlineData(1_000)]
    [InlineData(-5)]
    [InlineData(int.MaxValue)]
    public void Iterations_out_of_range_are_refused_but_zero_means_no_password(int iterations)
    {
        var file = File();
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), iterations);
        Assert.Equal(SettingsFileProblem.NotAllowed, Problem(file));
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), 0);
        Assert.False(SettingsFile.Check(file, _now).HasPassword);
    }

    [Fact]
    public void A_file_without_password_opens_without_one()
    {
        var file = SettingsFile.Write(_content, null, _now, null);

        Assert.Equal(new SettingsFileHeader(_now, null, HasPassword: false), SettingsFile.Check(file, _now));
        Assert.Equal(_content, SettingsFile.Read(file, null, _now.AddYears(1)));
        Assert.DoesNotContain("demo", Encoding.UTF8.GetString(file), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => SettingsFile.Read(file, Password, _now));
        Assert.Throws<ArgumentException>(() => SettingsFile.Read(File(), null, _now));
    }

    [Fact]
    public void A_changed_password_flag_is_found_out()
    {
        var file = File();
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), 0);

        Assert.False(SettingsFile.Check(file, _now).HasPassword);
        Assert.Equal(SettingsFileProblem.WrongPasswordOrDamaged, Assert.Throws<SettingsFileException>(() => SettingsFile.Read(file, null, _now)).Problem);
    }

    [Fact]
    public void A_version_1_file_is_still_read()
    {
        var file = File();
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(8), 1);
        var header = file[..58];
        var key = HKDF.DeriveKey(HashAlgorithmName.SHA256,
            Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(Password), header[14..30], SettingsFile.Iterations, HashAlgorithmName.SHA256, 32),
            32, info: "yaar-settings-v1"u8.ToArray());
        using (var aes = new AesGcm(key, 16))
        {
            aes.Encrypt(header.AsSpan(30, 12), _content, file.AsSpan(58, _content.Length), file.AsSpan(58 + _content.Length, 16), header);
        }

        Assert.True(SettingsFile.Check(file, _now).HasPassword);
        Assert.Equal(_content, SettingsFile.Read(file, Password, _now));

        // In version 1 there was no file without password: iterations 0 are out of range there.
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), 0);
        Assert.Equal(SettingsFileProblem.NotAllowed, Problem(file));
    }

    [Fact]
    public void Valid_until_24_hours()
    {
        var file = File();
        Assert.Equal(_content, SettingsFile.Read(file, Password, _now.AddHours(24).AddSeconds(-1)));
        Assert.Equal(SettingsFileProblem.Expired, Problem(file, now: _now.AddHours(24)));

        // Expired is said without the password; a wrong one changes nothing about it.
        Assert.Equal(SettingsFileProblem.Expired, Problem(file, "wrong password 12", _now.AddDays(2)));
        var backup = SettingsFile.Write(_content, Password, _now, null);
        Assert.Equal(_content, SettingsFile.Read(backup, Password, _now.AddYears(1)));
    }

    [Fact]
    public void Export_time_in_the_future_is_refused()
    {
        var file = File();
        Assert.Equal(_content, SettingsFile.Read(file, Password, _now.AddMinutes(-9)));
        Assert.Equal(SettingsFileProblem.Clock, Problem(file, now: _now.AddMinutes(-11)));
    }

    [Fact]
    public void Without_the_label_the_file_does_not_open()
    {
        var file = File();
        var header = file[..58];
        var key = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(Password), header[14..30], SettingsFile.Iterations, HashAlgorithmName.SHA256, 32);
        using var aes = new AesGcm(key, 16);
        var content = new byte[file.Length - 58 - 16];
        Assert.Throws<AuthenticationTagMismatchException>(() => aes.Decrypt(header[30..42], file[58..^16], file[^16..], content, header));

        var labelled = HKDF.DeriveKey(HashAlgorithmName.SHA256, key, 32, info: "yaar-settings-v1"u8.ToArray());
        using var right = new AesGcm(labelled, 16);
        right.Decrypt(header[30..42], file[58..^16], file[^16..], content, header);
        Assert.Equal(_content, content);
    }
}
