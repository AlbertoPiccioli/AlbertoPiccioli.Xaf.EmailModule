using DevExpress.ExpressApp;
using DevExpress.ExpressApp.ConditionalAppearance;
using DevExpress.ExpressApp.DC;
using DevExpress.ExpressApp.Model;
using DevExpress.Persistent.Base;
using DevExpress.Persistent.BaseImpl.EF;
using DevExpress.Persistent.Validation;
using System.ComponentModel;

namespace EmailModule.BusinessObjects;

/// <summary>
/// The EmailSettings class is designed for managing email configuration settings within an application that utilizes the DevExpress eXpressApp Framework (XAF).
/// The primary purpose of the EmailSettings class is to store and validate configuration details required for sending emails.
/// </summary>
[NavigationItem("Default")]
[ImageName("BO_EmailSettings")]
public class EmailSettings : BaseObject
{
    /// <summary>
    /// Identifying name of the email settings, useful for multi-account management.
    /// </summary>
    [Required]
    public virtual string Name { get; set; }

    /// <summary>
    /// Email provider to use for sending and reading emails.
    /// </summary>
    [XafDisplayName("Provider")]
    public virtual EmailProvider Provider { get; set; }

    // --- SMTP Settings ---

    /// <summary>
    /// Address of the SMTP server required to send emails.
    /// </summary>
    [RuleRequiredField("SmtpServerRequired", DefaultContexts.Save, TargetCriteria = "Provider = 0")]
    [Appearance("SmtpServerVisibility", Visibility = DevExpress.ExpressApp.Editors.ViewItemVisibility.Hide, Criteria = "Provider != 0")]
    public virtual string SmtpServer { get; set; }

    /// <summary>
    /// Port of the SMTP server, also required.
    /// </summary>
    [Appearance("SmtpPortVisibility", Visibility = DevExpress.ExpressApp.Editors.ViewItemVisibility.Hide, Criteria = "Provider != 0")]
    public virtual int SmtpPort { get; set; }

    [XafDisplayName("Abilita IMAP")]
    [Appearance("EnableImapVisibility", Visibility = DevExpress.ExpressApp.Editors.ViewItemVisibility.Hide, Criteria = "Provider != 0")]
    public virtual bool EnableImap { get; set; }

    [XafDisplayName("IMAP Server")]
    [Appearance("ImapServerVisibility", Visibility = DevExpress.ExpressApp.Editors.ViewItemVisibility.Hide, Criteria = "Provider != 0")]
    public virtual string ImapServer { get; set; }

    [XafDisplayName("IMAP Port")]
    [Appearance("ImapPortVisibility", Visibility = DevExpress.ExpressApp.Editors.ViewItemVisibility.Hide, Criteria = "Provider != 0")]
    public virtual int ImapPort { get; set; }

    [XafDisplayName("Cartella Posta inviata")]
    [Appearance("SentFolderVisibility", Visibility = DevExpress.ExpressApp.Editors.ViewItemVisibility.Hide, Criteria = "Provider != 0")]
    public virtual string SentFolder { get; set; }

    /// <summary>
    /// Username for authentication with the SMTP server, mandatory.
    /// </summary>
    [RuleRequiredField("UsernameRequired", DefaultContexts.Save, TargetCriteria = "Provider = 0")]
    [Appearance("UsernameVisibility", Visibility = DevExpress.ExpressApp.Editors.ViewItemVisibility.Hide, Criteria = "Provider != 0")]
    public virtual string Username { get; set; }

    /// <summary>
    /// Password for authentication, marked as a password field to hide the text in the UI.
    /// </summary>
    [RuleRequiredField("PasswordRequired", DefaultContexts.Save, TargetCriteria = "Provider = 0")]
    [PasswordPropertyText(true)]
    [Appearance("PasswordVisibility", Visibility = DevExpress.ExpressApp.Editors.ViewItemVisibility.Hide, Criteria = "Provider != 0")]
    public virtual string Password { get; set; }

    // --- Microsoft Graph Settings ---

    [XafDisplayName("Graph Tenant ID")]
    [RuleRequiredField("GraphTenantIdRequired", DefaultContexts.Save, TargetCriteria = "Provider = 1")]
    [Appearance("GraphTenantIdVisibility", Visibility = DevExpress.ExpressApp.Editors.ViewItemVisibility.Hide, Criteria = "Provider != 1")]
    public virtual string GraphTenantId { get; set; }

    [XafDisplayName("Graph Client ID")]
    [RuleRequiredField("GraphClientIdRequired", DefaultContexts.Save, TargetCriteria = "Provider = 1")]
    [Appearance("GraphClientIdVisibility", Visibility = DevExpress.ExpressApp.Editors.ViewItemVisibility.Hide, Criteria = "Provider != 1")]
    public virtual string GraphClientId { get; set; }

    [XafDisplayName("Graph Client Secret")]
    [RuleRequiredField("GraphClientSecretRequired", DefaultContexts.Save, TargetCriteria = "Provider = 1")]
    [PasswordPropertyText(true)]
    [Appearance("GraphClientSecretVisibility", Visibility = DevExpress.ExpressApp.Editors.ViewItemVisibility.Hide, Criteria = "Provider != 1")]
    public virtual string GraphClientSecret { get; set; }

    [XafDisplayName("Sender Email (Graph)")]
    [RuleRequiredField("GraphSenderEmailRequired", DefaultContexts.Save, TargetCriteria = "Provider = 1")]
    [RuleRegularExpression("GraphSenderEmailFormat", DefaultContexts.Save,
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        CustomMessageTemplate = "Inserire un indirizzo email valido.",
        TargetCriteria = "Provider = 1")]
    [Appearance("GraphSenderEmailVisibility", Visibility = DevExpress.ExpressApp.Editors.ViewItemVisibility.Hide, Criteria = "Provider != 1")]
    public virtual string GraphSenderEmail { get; set; }

    // --- Common Settings ---

    /// <summary>
    /// Demo mode: if active, emails are sent to a specific address instead of the real recipients.
    /// Useful for testing the setup without sending actual emails.
    /// </summary>
    public virtual bool DemoMode { get; set; }

    /// <summary>
    /// Email address for testing in demo mode. Must be a valid email address.
    /// </summary>
    [RuleRegularExpression(
        DefaultContexts.Save,
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        CustomMessageTemplate = "Inserire un indirizzo email valido.")]
    public virtual string DemoModeRecipient { get; set; }

    /// <summary>
    /// Hides this property in the UI. Uses a custom rule for validation:
    /// in demo mode, a valid email address must be specified for testing.
    /// </summary>
    [Browsable(false)]
    [RuleFromBoolProperty("ValidateDemoModeRecipient", DefaultContexts.Save, "Per il demo mode è necessario specificare un destinatario dei messaggi.", UsedProperties = nameof(DemoModeRecipient))]
    public bool ValidateDemoModeRecipient
    {
        get
        {
            // Validation only passes if, in demo mode, an email address has been specified.
            return DemoMode && !string.IsNullOrEmpty(DemoModeRecipient);
        }
    }

    public static EmailSettings Get(IObjectSpace objectSpace)
    {
        return objectSpace.GetObjects<EmailSettings>().FirstOrDefault();
    }
}