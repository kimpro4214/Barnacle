using System;

namespace Barnacle.Core
{
    public static class BigNumberFormatter
    {
        public static string Format(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "0";
            double abs = Math.Abs(value);
            string sign = value < 0 ? "-" : "";

            if (abs >= 1e15) return $"{sign}{abs / 1e15:F2}Qa";
            if (abs >= 1e12) return $"{sign}{abs / 1e12:F2}T";
            if (abs >= 1e9)  return $"{sign}{abs / 1e9:F2}B";
            if (abs >= 1e6)  return $"{sign}{abs / 1e6:F2}M";
            if (abs >= 1e4)  return $"{sign}{abs / 1e3:F1}K";
            return $"{sign}{Math.Round(abs):N0}";
        }
    }
}
