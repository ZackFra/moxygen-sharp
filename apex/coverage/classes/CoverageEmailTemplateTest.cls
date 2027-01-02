@IsTest
private class CoverageEmailTemplateTest {
    @IsTest
    static void renderStoredEmailTemplateMergesWhoAndWhat() {
        Account account = new Account(Name = 'Template Desk');
        insert account;
        Contact contact = new Contact(Email = 'person1@example.com', FirstName = 'Ada', LastName = 'Lovelace', AccountId = account.Id);
        insert contact;
        account = [SELECT Id, Name FROM Account WHERE Id = :account.Id];
        EmailTemplate template = insertTemplate(
            'Coverage Welcome',
            'Coverage_Welcome',
            'Hello {!Contact.FirstName}',
            'Account {!Account.Name} for {!Contact.FirstName}'
        );

        EmailTemplate stored = [
            SELECT Id, Name, DeveloperName, Subject, Body
            FROM EmailTemplate
            WHERE Id = :template.Id
        ];
        Assert.areEqual('Coverage Welcome', stored.Name, 'template name');
        Assert.areEqual('Coverage_Welcome', stored.DeveloperName, 'template developer name');
        Assert.areEqual('Hello {!Contact.FirstName}', stored.Subject, 'stored subject keeps merge fields');
        Assert.areEqual('Account {!Account.Name} for {!Contact.FirstName}', stored.Body, 'stored body keeps merge fields');

        Messaging.SingleEmailMessage rendered = Messaging.renderStoredEmailTemplate(template.Id, contact.Id, account.Id);
        Assert.areEqual('Hello Ada', rendered.getSubject(), 'rendered subject');
        Assert.areEqual('Account ' + account.Name + ' for Ada', rendered.getPlainTextBody(), 'rendered body');
        Assert.areEqual(template.Id, rendered.getTemplateId(), 'rendered template id');
        Assert.areEqual(contact.Id, rendered.getTargetObjectId(), 'rendered who id');
        Assert.areEqual(account.Id, rendered.getWhatId(), 'rendered what id');
    }

    @IsTest
    static void unresolvedMergeFieldsRenderBlank() {
        EmailTemplate template = insertTemplate(
            'Coverage Blank',
            'Coverage_Blank',
            'Hi {!Contact.FirstName}',
            'Missing {!Account.Name} and {!Contact.FirstName}'
        );

        Messaging.SingleEmailMessage rendered = Messaging.renderStoredEmailTemplate(template.Id, null, null);
        Assert.areEqual('Hi ', rendered.getSubject(), 'missing who renders blank');
        Assert.areEqual('Missing  and ', rendered.getPlainTextBody(), 'missing who and what render blank');
        Assert.isFalse(rendered.getPlainTextBody().contains('{!'), 'merge tokens are replaced');
    }

    @IsTest
    static void sendEmailFillsSubjectAndBodyFromTemplate() {
        Account account = new Account(Name = 'Send Desk');
        insert account;
        Contact contact = new Contact(FirstName = 'Grace', LastName = 'Hopper', Email = 'grace@example.com', AccountId = account.Id);
        insert contact;
        account = [SELECT Id, Name FROM Account WHERE Id = :account.Id];
        EmailTemplate template = insertTemplate(
            'Coverage Send',
            'Coverage_Send',
            'Welcome {!Contact.FirstName}',
            'Thanks {!Contact.FirstName} from {!Account.Name}'
        );

        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setTemplateId(template.Id);
        mail.setTargetObjectId(contact.Id);
        mail.setWhatId(account.Id);
        mail.setSaveAsActivity(false);

        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        Assert.isTrue(results[0].isSuccess(), 'template send succeeded');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'template send captured');

        Messaging.SingleEmailMessage captured = Messaging.sentEmails()[0];
        Assert.areEqual('Welcome Grace', captured.getSubject(), 'send filled subject');
        Assert.areEqual('Thanks Grace from ' + account.Name, captured.getPlainTextBody(), 'send filled body');
        Assert.areEqual(template.Id, captured.getTemplateId(), 'captured template id');
        Assert.areEqual('Coverage Send', captured.getTemplateName(), 'captured template name');
    }

    @IsTest
    static void sendEmailKeepsCallerSubjectAndBody() {
        Account account = new Account(Name = 'Keep Desk');
        insert account;
        Contact contact = new Contact(Email = 'person2@example.com', FirstName = 'Alan', LastName = 'Turing', AccountId = account.Id);
        insert contact;
        EmailTemplate template = insertTemplate(
            'Coverage Keep',
            'Coverage_Keep',
            'Template subject {!Contact.FirstName}',
            'Template body {!Account.Name}'
        );

        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setTemplateId(template.Id);
        mail.setTargetObjectId(contact.Id);
        mail.setWhatId(account.Id);
        mail.setSubject('Caller subject');
        mail.setPlainTextBody('Caller body');
        mail.setHtmlBody('<p>Caller html</p>');

        Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        Messaging.SingleEmailMessage captured = Messaging.sentEmails()[0];
        Assert.areEqual('Caller subject', captured.getSubject(), 'caller subject kept');
        Assert.areEqual('Caller body', captured.getPlainTextBody(), 'caller body kept');
        Assert.areEqual('<p>Caller html</p>', captured.getHtmlBody(), 'caller html kept');
    }

    @IsTest
    static void massEmailCapturesTemplateSend() {
        Opportunity firstDeal = new Opportunity(
            Name = 'Mass Deal One',
            StageName = 'Prospecting',
            CloseDate = Date.today()
        );
        Opportunity secondDeal = new Opportunity(
            Name = 'Mass Deal Two',
            StageName = 'Prospecting',
            CloseDate = Date.today()
        );
        insert new List<Opportunity>{ firstDeal, secondDeal };
        Contact first = new Contact(Email = 'person3@example.com', FirstName = 'Katherine', LastName = 'Johnson');
        Contact second = new Contact(Email = 'person4@example.com', FirstName = 'Dorothy', LastName = 'Vaughan');
        insert new List<Contact>{ first, second };
        firstDeal = [SELECT Id, Name FROM Opportunity WHERE Id = :firstDeal.Id];
        secondDeal = [SELECT Id, Name FROM Opportunity WHERE Id = :secondDeal.Id];
        EmailTemplate template = insertTemplate(
            'Coverage Mass',
            'Coverage_Mass',
            'Mass {!Contact.FirstName}',
            'Hello {!Contact.FirstName} at {!Opportunity.Name}'
        );

        Messaging.MassEmailMessage mail = new Messaging.MassEmailMessage();
        mail.setTemplateId(template.Id);
        mail.setTargetObjectIds(new Id[] { first.Id, second.Id });
        mail.setWhatIds(new Id[] { firstDeal.Id, secondDeal.Id });
        mail.setSaveAsActivity(false);
        mail.setDescription('Coverage mass');

        Assert.areEqual(2, mail.getTargetObjectIds().size(), 'mass target count');
        Assert.areEqual(template.Id, mail.getTemplateId(), 'mass template id');
        Assert.areEqual('Coverage mass', mail.getDescription(), 'mass description');

        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.MassEmailMessage[] { mail });
        Assert.isTrue(results[0].isSuccess(), 'mass send succeeded');
        Assert.areEqual(1, Messaging.sentMassEmails().size(), 'mass message captured');
        Assert.areEqual(2, Messaging.sentEmails().size(), 'one captured email per target');

        Messaging.SingleEmailMessage firstCaptured = Messaging.sentEmails()[0];
        Messaging.SingleEmailMessage secondCaptured = Messaging.sentEmails()[1];
        Assert.areEqual('Mass Katherine', firstCaptured.getSubject(), 'first mass subject');
        Assert.areEqual('Hello Katherine at ' + firstDeal.Name, firstCaptured.getPlainTextBody(), 'first mass body');
        Assert.areEqual(first.Id, firstCaptured.getTargetObjectId(), 'first mass target');
        Assert.areEqual(firstDeal.Id, firstCaptured.getWhatId(), 'first mass what id');
        Assert.areEqual('Mass Dorothy', secondCaptured.getSubject(), 'second mass subject');
        Assert.areEqual('Hello Dorothy at ' + secondDeal.Name, secondCaptured.getPlainTextBody(), 'second mass body');
        Assert.areEqual(second.Id, secondCaptured.getTargetObjectId(), 'second mass target');
        Assert.areEqual(secondDeal.Id, secondCaptured.getWhatId(), 'second mass what id');
    }

    private static EmailTemplate insertTemplate(String name, String developerName, String subject, String body) {
        EmailTemplate template = new EmailTemplate(
            Name = name,
            DeveloperName = developerName,
            FolderId = UserInfo.getUserId(),
            Subject = subject,
            Body = body
        );
        insert template;
        return template;
    }
}
