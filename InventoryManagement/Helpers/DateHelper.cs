using System;

namespace InventoryManagement.Helpers
{
    public static class DateHelper
    {
        public static DateTime GetNextMonday(DateTime date)
        {
            int daysUntilMonday = ((int)DayOfWeek.Monday - (int)date.DayOfWeek + 7) % 7;
            if (daysUntilMonday == 0) daysUntilMonday = 7;
            return date.AddDays(daysUntilMonday);
        }

        public static int GetWeekNumber(DateTime date)
        {
            return System.Globalization.ISOWeek.GetWeekOfYear(date);
        }
    }
}