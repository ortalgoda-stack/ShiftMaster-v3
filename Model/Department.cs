using System;

namespace Model
{
    public class Department : BaseEntity
    {
        public int BranchId { get; set; } = 1;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;

        public Department() : base() { }

        public Department(int id, int branchId, string name, string description = "", bool isActive = true)
            : base(id)
        {
            BranchId = branchId;
            Name = name;
            Description = description;
            IsActive = isActive;
        }
    }
}