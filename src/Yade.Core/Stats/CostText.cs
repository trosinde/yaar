using System.Globalization;

namespace Yade.Core.Stats;

/// <summary>An amount with the calls that have no price (change fix-costs-count-every-call): an unknown cost is never
/// shown as 0 and never hides the priced part, as in <c>12.40 USD + 37 calls without price</c>.</summary>
public static class CostText
{
    /// <summary>"12.40 USD", or "12.40 USD + 37 calls without price".</summary>
    public static string Of(decimal priced, int unpriced, string format = "0.00") =>
        priced.ToString(format, CultureInfo.InvariantCulture) + " USD" + Rest(unpriced);

    /// <summary>"12.400", or "12.400 + 1 call without price" – for a column whose title says USD.</summary>
    public static string Short(decimal priced, int unpriced, string format = "0.000") =>
        priced.ToString(format, CultureInfo.InvariantCulture) + Rest(unpriced);

    /// <summary>"", " + 1 call without price" or " + 37 calls without price".</summary>
    public static string Rest(int unpriced) => unpriced switch
    {
        <= 0 => "",
        1 => " + 1 call without price",
        _ => string.Create(CultureInfo.InvariantCulture, $" + {unpriced} calls without price"),
    };
}
