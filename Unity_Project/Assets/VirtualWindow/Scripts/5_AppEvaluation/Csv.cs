using System;
using System.Globalization;
using System.Linq;

namespace VirtualWindow
{
    /// <summary>Writes table rows with a dot as decimal sign, whatever language Windows uses.</summary>
    public static class Csv
    {
        public static string Row(params object[] cells) => string.Join(",", cells.Select(c =>
            c is float f ? f.ToString("0.####", CultureInfo.InvariantCulture)
            : c is double d ? d.ToString("0.####", CultureInfo.InvariantCulture)
            : Convert.ToString(c, CultureInfo.InvariantCulture)));
    }
}
