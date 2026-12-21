using DevExpress.ExpressApp;
using DevExpress.ExpressApp.DC;
using DevExpress.Persistent.Validation;

namespace EmailModule.BusinessObjects;

[DomainComponent]
public class EmailTestInput : NonPersistentBaseObject
{
    [RuleRequiredField(DefaultContexts.Save)]
    [RuleRegularExpression(
        DefaultContexts.Save,
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        CustomMessageTemplate = "Inserire un indirizzo email valido.")]
    public string EmailAddress { get; set; }
}
