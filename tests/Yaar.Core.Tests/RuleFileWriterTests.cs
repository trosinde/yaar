using Yaar.Core.Gym;

namespace Yaar.Core.Tests;

public class RuleFileWriterTests
{
    [Fact]
    public void Existing_field_is_replaced_and_missing_field_added()
    {
        const string text = "---\nid: A-001\nstatus: draft\nmodel: old  \n---\n\n# Title\n";

        var changed = RuleFileWriter.SetFields(text, [("status", "observe"), ("model", "model-b"), ("severity", "major")]);

        Assert.Equal("---\nid: A-001\nstatus: observe\nmodel: model-b\nseverity: major\n---\n\n# Title\n", changed);
    }

    [Fact]
    public void Crlf_and_other_lines_are_kept()
    {
        const string text = "---\r\nid: A-001\r\ntags: [a]   # keep\r\nstatusx: 1\r\n---\r\nbody: status: x\r\n";

        var changed = RuleFileWriter.SetFields(text, [("status", "released")]);

        Assert.Equal("---\r\nid: A-001\r\ntags: [a]   # keep\r\nstatusx: 1\r\nstatus: released\r\n---\r\nbody: status: x\r\n", changed);
    }

    [Fact]
    public void File_without_front_matter_is_refused() =>
        Assert.Throws<InvalidOperationException>(() => RuleFileWriter.SetFields("# Title\n", [("status", "observe")]));
}
