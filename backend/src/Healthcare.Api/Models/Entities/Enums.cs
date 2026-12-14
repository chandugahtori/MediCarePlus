namespace Healthcare.Api.Models.Entities;

/// <summary>Application roles. Stored as plain strings in the Users table.</summary>
public static class UserRoles
{
    public const string Admin = "Admin";
    public const string Doctor = "Doctor";
    public const string Patient = "Patient";
    public const string FrontDesk = "FrontDesk";

    public static readonly string[] All = { Admin, Doctor, Patient, FrontDesk };
}

public enum PreAuthStatus
{
    Draft = 0,
    Pending = 1,
    Approved = 2,
    Rejected = 3
}

public enum AppointmentStatus
{
    Scheduled = 0,
    Completed = 1,
    Cancelled = 2,
    NoShow = 3
}

public enum PatientStatus
{
    Active = 0,
    Inactive = 1,
    Deceased = 2
}

public enum Gender
{
    Unknown = 0,
    Male = 1,
    Female = 2,
    Other = 3
}
