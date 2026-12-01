using EsignatureDemo.Infrastructure;

namespace EsignatureDemo.Contracts;

public static class Messages
{
    public const string Email = "Please enter a valid email address.";
    public const string OrganizationName = "Please enter the organization name.";
    public const string Password = "The password must be at least 6 characters long.";
    public const string EventName = "Please enter the event name.";
    public const string EventKind = "Please choose the event type.";
    public const string EventDate = "Please enter the event date.";
    public const string PastDate = "The event date cannot be in the past.";
    public const string FullName = "Please enter your full name.";
    public const string SignerName = "Please enter a name for every signer.";
    public const string Template = "Please choose a template.";
    public const string OwnTemplate = "Please choose one of your templates.";
    public const string TemplateName = "Please enter the template name.";
    public const string TemplateRoles = "Please list the parties of the template.";
    public const string Credentials = "The email or password is incorrect.";
    public const string EmailTaken = "An account with this email already exists.";
    public const string DemoAccount = "This demo account is not available.";
    public const string AlreadyRegistered = "This email is already registered for this event.";
    public const string RegistrationClosed = "Registration is closed for this event.";
    public const string RegistrationNotOpen = "Registration is not open yet. Please check back later.";
    public const string RegistrationUnavailable = "Registration is unavailable right now. Please contact the organizer.";
    public const string MissingFields = "Please add at least one field before inviting signers.";
    public const string Service = "We could not reach the document service. Please try again.";
    public const string Webhook = "The webhook could not be verified.";
    public const string NoFiles = "Please upload at least one PDF.";
    public const string PdfOnly = "Please upload PDF files only.";

    public static readonly string TooManyFiles = $"You can upload up to {Uploads.MaxFiles} files at once.";
    public static readonly string FileTooLarge = $"Files can be up to {Uploads.MaxFileSize / (1024 * 1024)} MB.";
}