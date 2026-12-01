using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

using EsignatureDemo.Models;

namespace EsignatureDemo.Contracts;

public record SignupRequest
{
    [Required(ErrorMessage = Messages.OrganizationName)]
    public string? Name { get; init; }

    [Required(ErrorMessage = Messages.Email)]
    [EmailAddress(ErrorMessage = Messages.Email)]
    public string? Email { get; init; }

    [Required(ErrorMessage = Messages.Password)]
    [MinLength(6, ErrorMessage = Messages.Password)]
    public string? Password { get; init; }
}

public record LoginRequest
{
    public string? Email { get; init; }
    public string? Password { get; init; }
}

public record DemoLoginRequest
{
    public string? Email { get; init; }
}

public record EventCreateRequest
{
    [Required(ErrorMessage = Messages.EventName)]
    public string? Name { get; init; }

    [Required(ErrorMessage = Messages.EventKind)]
    public EventKind? Kind { get; init; }

    [Required(ErrorMessage = Messages.EventDate)]
    public DateOnly? StartsOn { get; init; }

    public string? Description { get; init; }
}

// A PATCH body: a property that is left out keeps its stored value.
public record EventUpdateRequest : IValidatableObject
{
    private string? _description;

    public string? Name { get; init; }
    public EventKind? Kind { get; init; }
    public DateOnly? StartsOn { get; init; }

    public string? Description
    {
        get => _description;
        init
        {
            _description = value;
            HasDescription = true;
        }
    }

    // Tells a description that was left out from an explicit null, which clears the stored one.
    [JsonIgnore]
    public bool HasDescription { get; private set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Name is not null && string.IsNullOrWhiteSpace(Name))
        {
            yield return new ValidationResult(Messages.EventName, [nameof(Name)]);
        }
    }
}

public record EventTemplateRequest
{
    [Required(ErrorMessage = Messages.Template)]
    public int? TemplateId { get; init; }
}

public record TemplateRequest
{
    [Required(ErrorMessage = Messages.TemplateName)]
    public string? Name { get; init; }

    [Required(ErrorMessage = Messages.TemplateRoles)]
    public List<string?>? Roles { get; init; }
}

public record SignerRequest
{
    public string? Role { get; init; }
    public string? Name { get; init; }
    public string? Email { get; init; }
}

public record MessageRequest
{
    public string? Subject { get; init; }
    public string? Body { get; init; }
}

public record InvitationRequest : IValidatableObject
{
    private static readonly EmailAddressAttribute EmailRule = new();

    public List<SignerRequest>? Signers { get; init; }
    public bool SendEmail { get; init; }
    public MessageRequest? Message { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Signers is not { Count: > 0 } || Signers.Any(signer => signer is null || string.IsNullOrWhiteSpace(signer.Name)))
        {
            yield return new ValidationResult(Messages.SignerName, [nameof(Signers)]);
        }
        else if (Signers.Any(signer => !string.IsNullOrWhiteSpace(signer.Email) && !EmailRule.IsValid(signer.Email.Trim())))
        {
            yield return new ValidationResult(Messages.Email, [nameof(Signers)]);
        }
    }
}

public record DocumentRequest : InvitationRequest
{
    [Required(ErrorMessage = Messages.Template)]
    public int? TemplateId { get; init; }
}

public record RegistrationRequest
{
    [Required(ErrorMessage = Messages.FullName)]
    public string? Name { get; init; }

    [Required(ErrorMessage = Messages.Email)]
    [EmailAddress(ErrorMessage = Messages.Email)]
    public string? Email { get; init; }
}