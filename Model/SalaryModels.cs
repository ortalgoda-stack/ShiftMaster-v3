using System;

namespace Model
{
    public class EmployeeSalarySettings
    {
        public int UserId { get; set; }
        public decimal HourlyRate { get; set; } = 35.00m;
        public string TravelMode { get; set; } = "Daily"; // Daily = לפי יום עבודה, Monthly = חופשי חודשי
        public decimal TravelAmount { get; set; } = 15.00m;
        public int HolidayMultiplierPercent { get; set; } = 150; // תעריף שבת / חג באחוזים
        public int OvertimeMultiplierPercent { get; set; } = 125; // תעריף שעות נוספות (מעל 8 שעות)
        public decimal MonthlyBonus { get; set; } = 0.00m; // בונוס חודשי קבוע
    }

    public class WorkHourLog
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public int? ShiftId { get; set; }
        public DateTime WorkDate { get; set; } = DateTime.Today;
        public string Department { get; set; } = string.Empty;
        public TimeSpan StartTime { get; set; } = new TimeSpan(8, 0, 0);
        public TimeSpan EndTime { get; set; } = new TimeSpan(16, 0, 0);
        public bool IsHolidayOrShabbat { get; set; }
        public decimal ShiftBonus { get; set; }
        public string? Notes { get; set; }
    }
}