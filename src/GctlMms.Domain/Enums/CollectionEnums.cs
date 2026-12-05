namespace GctlMms.Domain.Enums;

public enum CollectionStatus
{
    Posted = 0,
    Reversed = 1
}

public enum CollectionPaymentType
{
    Regular = 0,
    Partial = 1,
    Advance = 2,
    Settlement = 3
}

public enum RecoveryStage
{
    SoftReminder = 0,
    FieldVisit = 1,
    ManagerEscalation = 2,
    FinalLegalNotice = 3,
    Recovered = 4
}
