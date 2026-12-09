namespace BUTR.Site.NexusMods.Application.Shared.Models;

public enum CredentialStatus
{
    Valid,

    Invalid,

    Transient,
}

public readonly record struct CredentialCheck<T>(CredentialStatus Status, T? Value)
{
    public bool IsValid => Status == CredentialStatus.Valid;
    public bool IsInvalid => Status == CredentialStatus.Invalid;
    public bool IsTransient => Status == CredentialStatus.Transient;

    public static CredentialCheck<T> Valid(T value) => new(CredentialStatus.Valid, value);
    public static CredentialCheck<T> Invalid() => new(CredentialStatus.Invalid, default);
    public static CredentialCheck<T> Transient() => new(CredentialStatus.Transient, default);
}