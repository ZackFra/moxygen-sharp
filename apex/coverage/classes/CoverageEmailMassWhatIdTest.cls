@IsTest
private class CoverageEmailMassWhatIdTest {

    @IsTest
    static void massEmailRejectsMismatchedWhatIdsLength() {
        Contact first = new Contact(Email = 'person1@example.com', FirstName = 'Length', LastName = 'One');
        Contact second = new Contact(Email = 'person2@example.com', FirstName = 'Length', LastName = 'Two');
        insert new List<Contact>{ first, second };
        Opportunity deal = new Opportunity(
            Name = 'Length Deal',
            StageName = 'Prospecting',
            CloseDate = Date.today()
        );
        insert deal;

        Messaging.MassEmailMessage mail = massMail(new Id[] { first.Id, second.Id });
        mail.setWhatIds(new Id[] { deal.Id });

        Boolean thrown = false;
        try {
            Messaging.sendEmail(new Messaging.MassEmailMessage[] { mail });
        } catch (EmailException error) {
            thrown = true;
            Assert.isTrue(
                error.getMessage().contains('whatIds'),
                'default allOrNothing throws the whatIds length error'
            );
        }

        Assert.isTrue(thrown, 'mismatched whatIds length throws EmailException');
        Assert.areEqual(0, Messaging.sentMassEmails().size(), 'mismatched whatIds are not captured');
        Assert.areEqual(0, Messaging.sentEmails().size(), 'mismatched whatIds are not sent');
    }

    @IsTest
    static void massEmailAllOrNothingFalseReturnsMismatchedWhatIdsError() {
        Contact first = new Contact(Email = 'person3@example.com', FirstName = 'Pair', LastName = 'One');
        Contact second = new Contact(Email = 'person4@example.com', FirstName = 'Pair', LastName = 'Two');
        insert new List<Contact>{ first, second };
        Opportunity deal = new Opportunity(
            Name = 'Pair Deal',
            StageName = 'Prospecting',
            CloseDate = Date.today()
        );
        insert deal;

        Messaging.MassEmailMessage allowed = massMail(new Id[] { first.Id });
        Messaging.MassEmailMessage mismatched = massMail(new Id[] { first.Id, second.Id });
        mismatched.setWhatIds(new Id[] { deal.Id });

        Messaging.SendEmailResult[] results = Messaging.sendEmail(
            new Messaging.MassEmailMessage[] { allowed, mismatched },
            false
        );
        Assert.isTrue(results[0].isSuccess(), 'mass email without whatIds still sends');
        Assert.isFalse(results[1].isSuccess(), 'mismatched whatIds length fails');
        Assert.areEqual('INVALID_ID_FIELD', results[1].getErrors()[0].getStatusCode(), 'whatIds length status');
        Assert.isTrue(
            results[1].getErrors()[0].getMessage().contains('whatIds'),
            'whatIds length message'
        );
        Assert.areEqual(1, Messaging.sentMassEmails().size(), 'only the allowed mass message is captured');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'only the allowed recipient is sent');
    }

    @IsTest
    static void massEmailRejectsMixedTargetTypes() {
        Contact contact = new Contact(Email = 'person5@example.com', FirstName = 'Mixed', LastName = 'Contact');
        insert contact;
        Lead lead = new Lead(Email = 'person6@example.com', FirstName = 'Mixed', LastName = 'Lead', Company = 'Coverage Co');
        insert lead;

        Messaging.MassEmailMessage mail = massMail(new Id[] { contact.Id, lead.Id });

        Boolean thrown = false;
        try {
            Messaging.sendEmail(new Messaging.MassEmailMessage[] { mail });
        } catch (EmailException error) {
            thrown = true;
            Assert.isTrue(
                error.getMessage().contains('same type'),
                'default allOrNothing throws the mixed target type error'
            );
        }

        Assert.isTrue(thrown, 'mixed target types throw EmailException');
        Assert.areEqual(0, Messaging.sentMassEmails().size(), 'mixed target types are not captured');
        Assert.areEqual(0, Messaging.sentEmails().size(), 'mixed target types are not sent');

        Messaging.SendEmailResult[] results = Messaging.sendEmail(
            new Messaging.MassEmailMessage[] { mail },
            false
        );
        Assert.isFalse(results[0].isSuccess(), 'allOrNothing false returns the mixed target type error');
        Assert.areEqual('INVALID_ID_FIELD', results[0].getErrors()[0].getStatusCode(), 'mixed target type status');
        Assert.isTrue(
            results[0].getErrors()[0].getMessage().contains('same type'),
            'mixed target type message'
        );
        Assert.areEqual(0, Messaging.sentMassEmails().size(), 'failed mixed target types stay uncaptured');
    }

    @IsTest
    static void massEmailRejectsDisallowedWhatIdType() {
        Account account = new Account(Name = 'Disallowed Desk');
        insert account;
        Contact contact = new Contact(Email = 'person7@example.com', FirstName = 'Disallowed', LastName = 'Contact', AccountId = account.Id);
        insert contact;

        Messaging.MassEmailMessage mail = massMail(new Id[] { contact.Id });
        mail.setWhatIds(new Id[] { account.Id });

        Boolean thrown = false;
        try {
            Messaging.sendEmail(new Messaging.MassEmailMessage[] { mail });
        } catch (EmailException error) {
            thrown = true;
            Assert.isTrue(
                error.getMessage().contains('contracts, cases, products and opportunities'),
                'default allOrNothing throws the disallowed whatId type error'
            );
        }

        Assert.isTrue(thrown, 'Account whatIds throw EmailException');
        Assert.areEqual(0, Messaging.sentMassEmails().size(), 'disallowed whatId types are not captured');
        Assert.areEqual(0, Messaging.sentEmails().size(), 'disallowed whatId types are not sent');

        Messaging.SendEmailResult[] results = Messaging.sendEmail(
            new Messaging.MassEmailMessage[] { mail },
            false
        );
        Assert.isFalse(results[0].isSuccess(), 'allOrNothing false returns the disallowed whatId type error');
        Assert.areEqual('INVALID_ID_FIELD', results[0].getErrors()[0].getStatusCode(), 'disallowed whatId status');
        Assert.isTrue(
            results[0].getErrors()[0].getMessage().contains('contracts, cases, products and opportunities'),
            'disallowed whatId type message'
        );
        Assert.areEqual(0, Messaging.sentMassEmails().size(), 'failed disallowed whatIds stay uncaptured');
    }

    private static Messaging.MassEmailMessage massMail(Id[] targetIds) {
        Messaging.MassEmailMessage mail = new Messaging.MassEmailMessage();
        if ([SELECT COUNT() FROM EmailTemplate] == 0) {
            EmailTemplate massTemplate = new EmailTemplate(FolderId = UserInfo.getUserId(), Name = 'Mass', DeveloperName = 'Mass_T', Subject = 's', Body = 'b');
            insert massTemplate;
        }
        mail.setTemplateId([SELECT Id FROM EmailTemplate LIMIT 1].Id);
        mail.setTargetObjectIds(targetIds);
        mail.setSaveAsActivity(false);
        mail.setDescription('Mass whatIds');
        return mail;
    }
}
