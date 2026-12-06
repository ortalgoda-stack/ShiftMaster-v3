using System;

namespace Model
{
    public class Shift : BaseEntity
    {
        public int BranchId { get; set; } = 1;
        public string Department { get; set; } = string.Empty; // עמדת עבודה: טלפנות, משרד, שער וכו'
        public string ShiftType { get; set; } = string.Empty;  // בוקר, צהריים, ערב, לילה
        public DateTime ShiftDate { get; set; } = DateTime.Today;
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public int RequiredWorkers { get; set; } = 1;
        public bool IsActive { get; set; } = true;

        public Shift() : base() { }
    }
}