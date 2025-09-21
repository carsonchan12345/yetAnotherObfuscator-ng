using System;

namespace SampleApp
{
    internal class Helper
    {
        public int Field;
        public override string ToString() => $"value:{Field}";
    }

    internal class Worker
    {
        public int Field;
        public static string StaticValue = "unchanged";

        public string Run(long start, double multiplier, bool flag)
        {
            long doubled = start * 2;
            double scaled = doubled * multiplier;
            string result = StaticValue;

            if (flag && scaled > 10.0)
            {
                var helper = new Helper();
                helper.Field = (int)(scaled % int.MaxValue);
                Field = helper.Field;
                StaticValue = helper.ToString();

                switch (helper.Field % 3)
                {
                    case 0:
                        result = "zero";
                        break;
                    case 1:
                        result = StaticValue;
                        break;
                    default:
                        result = helper.ToString();
                        break;
                }
            }

            return result;
        }
    }

    internal static class Program
    {
        private static int Compute(int a, int b)
        {
            int sum = a + b;
            return sum - (a / 2) + (b % 3);
        }

        private static void Main(string[] args)
        {
            Console.WriteLine("SampleApp starting...");
            Console.WriteLine($"Compute(6, 9) = {Compute(6, 9)}");

            var worker = new Worker();
            string message = worker.Run(3, 4.25, true);
            Console.WriteLine($"Worker message: {message}");
            Console.WriteLine($"Worker field: {worker.Field}");
            Console.WriteLine($"Static value: {Worker.StaticValue}");

            string fallback = worker.Run(2, 1.25, false);
            Console.WriteLine($"Fallback message: {fallback}");
        }
    }
}
