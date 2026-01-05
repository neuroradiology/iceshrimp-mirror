using System.Text.RegularExpressions;

namespace Iceshrimp.Backend.Core.Helpers;

public static partial class RegexHelpers
{
    [GeneratedRegex(@"^[\w.!#$%&'*+/=?^`{|}~-]+@[a-z\d](?:[a-z\d-]{0,61}[a-z\d])?(?:\.[a-z\d](?:[a-z\d-]{0,61}[a-z\d])?)*$",
                    RegexOptions.IgnoreCase)]
    public static partial Regex EmailRegex();
}
