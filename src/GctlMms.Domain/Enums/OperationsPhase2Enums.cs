namespace GctlMms.Domain.Enums;

public enum ProvisionRunStatus
{
    Draft = 0,
    Posted = 1,
    Reversed = 2
}

public enum BackupOperationStatus
{
    Created = 1,
    Verified = 2,
    Failed = 3
}

public enum RestoreOperationStatus
{
    PendingConfirmation = 0,
    Completed = 1,
    Rejected = 2,
    Failed = 3
}
