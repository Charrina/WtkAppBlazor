using System;
using System.Collections.Generic;
using System.Linq;

namespace WtkApp.Models
{
    public class Alter
    {
        private readonly char[] separator = ['-', '/', '\\', ','];
        private const int MinAge = 0;
        private const int MaxAge = 99;
        public int? MinValue { get; set; }
        public int? MaxValue { get; set; }
        public string Jahrgänge
        {
            get
            {
                if (MinValue is null)
                    return (DateTime.Now.Year - MaxAge).ToString();
                if (MaxValue is null)
                    return (DateTime.Now.Year - MinAge).ToString();
                return $"{DateTime.Now.Year - MaxValue}-{DateTime.Now.Year - MinValue}";
            }
        }

        /// <summary>
        /// Parses age input like "8", "12/13", "14-17" and sets age ranges with validation
        /// </summary>
        /// <param name="input">Age input string (e.g., "8", "12/13", "14-17")</param>
        public Alter(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                MinValue = MinAge;
                MaxValue = MaxAge;
                return;
            }

            input = input.Trim();

            // Handle range format (e.g., "14-17")
            if (input.IndexOfAny(separator) >= 0)
            {
                var parts = input.Split(separator);
                if (int.TryParse(parts[0].Trim(), out int start) && int.TryParse(parts[1].Trim(), out int end))
                {
                    MinValue = Math.Max(start, MinAge);
                    MaxValue = Math.Min(end, MaxAge);
                }
            }
            else if (int.TryParse(input, out int age))
            {
                MinValue = MaxValue = age;
                return;
            }
            else
            {
                // Invalid input, set to default range
                MinValue = MinAge;
                MaxValue = MaxAge;
            }
        }

        internal string GetString()
        {
            if (MinValue is null)
                MinValue = MinAge;
            if (MaxValue is null)
                MaxValue = MaxAge;
            return $"{MinValue}-{MaxValue}";
        }
    }
}
