using System;

namespace Model
{
    public class Branch : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public string JoinCode { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;

        public Branch() : base() { }

        public Branch(int id, string name, string location, string joinCode, bool isActive = true)
            : base(id)
        {
            Name = name;
            Location = location;
            JoinCode = joinCode;
            IsActive = isActive;
        }
    }
}