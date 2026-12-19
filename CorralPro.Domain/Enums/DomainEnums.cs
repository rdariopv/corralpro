namespace CorralPro.Domain.Enums;

public enum SubscriptionStatus
{
    Trial,
    Active,
    Expired,
    Suspended
}

public enum UserRole
{
    Owner,
    Manager,
    Milker,
    Veterinarian,
    Auditor,
    SuperAdmin
}

public enum SystemSettingValueType
{
    STRING,
    INT,
    DECIMAL,
    BOOL,
    JSON
}

public enum PaddockStatus
{
    Resting,
    Occupied,
    Renovating
}

public enum AnimalSex
{
    F,
    M
}

public enum AnimalStage
{
    Calf,
    Heifer,
    MilkingCow,
    DryCow,
    Bull,
    Cow,
    YoungBull,
    Sheep
}

public enum AnimalStatus
{
    Active,
    Sold,
    Dead,
    Culled
}

public enum ProductiveStatus
{
    MILKING,
    DRY,
    PREGNANT,
    GROWING
}

public enum FarmEventCategory
{
    BIRTH,
    DEATH,
    SICKNESS,
    INFRASTRUCTURE,
    GENERAL
}

public enum MovementType
{
    Entry,
    Exit
}

public enum MilkingShift
{
    AM,
    PM,
    Third
}

public enum CaptureMethod
{
    Voice,
    OcrPhoto,
    Manual
}

public enum KardexEventType
{
    Weight,
    Vaccine,
    Treatment,
    Calving,
    DryOff,
    Sale,
    Death,
    Note
}

public enum AuditType
{
    MilkingHygiene,
    BpgCompliance,
    PastureQuality,
    Biosecurity
}

public enum AuditStatus
{
    Draft,
    Submitted,
    Approved
}

public enum PaymentStatus
{
    Pending,
    Paid,
    Approved,
    Rejected,
    Expired
}

public enum IntegrationEventStatus
{
    Pending,
    Published,
    Failed
}
