using DevExpress.ExpressApp;
using DevExpress.ExpressApp.SystemModule;
using EmailModule.BusinessObjects;

namespace EmailModule.Controllers;

public partial class EmailSettingsListViewController : ViewController
{
    public EmailSettingsListViewController()
    {
        InitializeComponent();
        TargetObjectType = typeof(EmailSettings);
    }
    protected override void OnActivated()
    {
        base.OnActivated();

        var objectSpace = View.ObjectSpace;
        var settingsCount = objectSpace.GetObjectsCount(typeof(EmailSettings), null);

        var newAction = Frame.GetController<NewObjectViewController>()?.NewObjectAction;
        if (settingsCount >= 1)
        {
            newAction?.Active.SetItemValue("LimitToOneInstance", false);
        }
        else
        {
            newAction?.Active.RemoveItem("LimitToOneInstance");
        }
    }

    protected override void OnDeactivated()
    {
        var newAction = Frame.GetController<NewObjectViewController>()?.NewObjectAction;
        newAction?.Active.RemoveItem("LimitToOneInstance");

        base.OnDeactivated();
    }
}
