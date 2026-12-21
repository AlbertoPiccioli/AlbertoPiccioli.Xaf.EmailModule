using DevExpress.ExpressApp;
using DevExpress.ExpressApp.Actions;
using DevExpress.ExpressApp.Editors;
using DevExpress.Persistent.Base;
using EmailModule.BusinessObjects;
using System.Text.RegularExpressions;

namespace EmailModule.Controllers;

public partial class EmailSettingsDetailViewController : ViewController
{
    public EmailSettingsDetailViewController()
    {
        InitializeComponent();
        // Target required Views (via the TargetXXX properties) and create their Actions.
        TargetObjectType = typeof(EmailSettings);
        TargetViewType = ViewType.DetailView;

        PopupWindowShowAction sendTestEmailAction = new PopupWindowShowAction(this, "SendTestEmailAction", PredefinedCategory.Edit)
        {
            Caption = "Verifica impostazioni",
            ToolTip = "Invia un messaggio di posta elettronica per testare le impostazioni di invio."
        };

        sendTestEmailAction.CustomizePopupWindowParams += SendTestEmailAction_CustomizePopupWindowParams;
        sendTestEmailAction.Execute += SendTestEmailAction_Execute;
    }

    private void SendTestEmailAction_CustomizePopupWindowParams(object sender, CustomizePopupWindowParamsEventArgs e)
    {
        IObjectSpace objectSpace = Application.CreateObjectSpace(typeof(EmailTestInput));
        var detailView = Application.CreateDetailView(objectSpace, objectSpace.CreateObject<EmailTestInput>());
        detailView.ViewEditMode = ViewEditMode.Edit;
        e.View = detailView;
    }

    private void SendTestEmailAction_Execute(object sender, PopupWindowShowActionExecuteEventArgs e)
    {
        var emailInput = e.PopupWindowViewCurrentObject as EmailTestInput;
        if (emailInput != null &&
            !string.IsNullOrEmpty(emailInput.EmailAddress) &&
            Regex.IsMatch(emailInput.EmailAddress, @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.IgnoreCase))
        {
            SendTestEmail(emailInput.EmailAddress, View.CurrentObject as EmailSettings);
        }
    }

    private void SendTestEmail(string emailAddress, EmailSettings settings)
    {
        EmailService emailService = new EmailService(settings);

        var result = emailService.TestSettings(emailAddress);

        if (result.Success)
        {
            Application.ShowViewStrategy.ShowMessage("Email inviata con successo!", InformationType.Success, 4000, InformationPosition.Top);
        }
        else
        {
            // Mostra un messaggio di errore con dettagli dell'eccezione
            Application.ShowViewStrategy.ShowMessage($"Errore nell'invio dell'email: {result.Exception}", InformationType.Error, 4000, InformationPosition.Top);
        }
    }
}
