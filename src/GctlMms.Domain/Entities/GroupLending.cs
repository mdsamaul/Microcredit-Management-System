using GctlMms.Domain.Common;

namespace GctlMms.Domain.Entities;

public class Samity : TenantBaseEntity
{
    public string SamityCode { get; set; } = string.Empty; // e.g., SMT-001
    public string Name { get; set; } = string.Empty;
    public string CenterName { get; set; } = string.Empty;
    public Guid BranchId { get; set; }
    public Guid? LeaderMemberId { get; set; }
    public string MeetingDay { get; set; } = "Sunday";
    public string MeetingTime { get; set; } = "10:00";
    public string Status { get; set; } = "Active"; // Active / Inactive

    public Branch? Branch { get; set; }
    public Member? LeaderMember { get; set; }
    public ICollection<SamityMember> Members { get; set; } = new List<SamityMember>();
}

public class SamityMember : TenantBaseEntity
{
    public Guid SamityId { get; set; }
    public Guid MemberId { get; set; }

    public Samity? Samity { get; set; }
    public Member? Member { get; set; }
}

public class SmsReminderLog : TenantBaseEntity
{
    public string LogCode { get; set; } = string.Empty;
    public Guid? MemberId { get; set; }
    public string MemberName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string SamityName { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime SentAtUtc { get; set; } = DateTime.UtcNow;
}
