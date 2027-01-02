@IsTest
private class CoverageEmailRenderTest {
    @IsTest
    static void renderEmailTemplateMergesWhoAndWhat() {
        Account account = new Account(Name = 'Render Desk');
        insert account;
        Contact contact = new Contact(Email = 'person1@example.com', FirstName = 'Ada', LastName = 'Lovelace', AccountId = account.Id);
        insert contact;
        account = [SELECT Id, Name FROM Account WHERE Id = :account.Id];

        List<String> bodies = new List<String>{
            'Hello {!Contact.FirstName}',
            'Account {!Account.Name} for {!Contact.FirstName}',
            '<p>Related {!Account.Name}</p>'
        };
        Integer queriesBefore = Limits.getQueries();
        List<Messaging.RenderEmailTemplateBodyResult> results = Messaging.renderEmailTemplate(
            contact.Id,
            account.Id,
            bodies
        );

        Assert.areEqual(3, results.size(), 'one result per body');
        Assert.areEqual(queriesBefore + 3, Limits.getQueries(), 'one query per body');
        Assert.isTrue(results[0].getSuccess(), 'first body succeeded');
        Assert.areEqual('Hello Ada', results[0].getMergedBody(), 'first merged body');
        Assert.isNull(results[0].getErrors(), 'first body has no errors');
        Assert.isTrue(results[1].getSuccess(), 'second body succeeded');
        Assert.areEqual('Account ' + account.Name + ' for Ada', results[1].getMergedBody(), 'second merged body');
        Assert.isTrue(results[2].getSuccess(), 'third body succeeded');
        Assert.areEqual('<p>Related ' + account.Name + '</p>', results[2].getMergedBody(), 'html merged body');
    }

    @IsTest
    static void storedTemplateBodiesRenderThroughRenderEmailTemplate() {
        Account account = new Account(Name = 'Stored Render Desk');
        insert account;
        Contact contact = new Contact(FirstName = 'Grace', LastName = 'Hopper', Email = 'grace.render@example.com', AccountId = account.Id);
        insert contact;
        account = [SELECT Id, Name FROM Account WHERE Id = :account.Id];
        EmailTemplate template = insertTemplate(
            'Coverage Render',
            'Coverage_Render',
            'Welcome {!Contact.FirstName}',
            'Thanks {!Contact.FirstName} from {!Account.Name}'
        );
        EmailTemplate stored = [
            SELECT Id, Subject, Body
            FROM EmailTemplate
            WHERE Id = :template.Id
        ];

        List<Messaging.RenderEmailTemplateBodyResult> results = Messaging.renderEmailTemplate(
            String.valueOf(contact.Id),
            String.valueOf(account.Id),
            new String[] { stored.Subject, stored.Body }
        );
        Assert.areEqual(2, results.size(), 'subject and body results');
        Assert.areEqual('Welcome Grace', results[0].getMergedBody(), 'rendered stored subject');
        Assert.areEqual('Thanks Grace from ' + account.Name, results[1].getMergedBody(), 'rendered stored body');

        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setTargetObjectId(contact.Id);
        mail.setWhatId(account.Id);
        mail.setSubject(results[0].getMergedBody());
        mail.setPlainTextBody(results[1].getMergedBody());
        mail.setHtmlBody('<p>' + results[1].getMergedBody() + '</p>');
        mail.setSaveAsActivity(false);
        mail.setToAddresses(new String[] { contact.Email });

        Messaging.SendEmailResult[] sendResults = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        Assert.isTrue(sendResults[0].isSuccess(), 'rendered template send succeeded');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'rendered template send captured');
        Messaging.SingleEmailMessage captured = Messaging.sentEmails()[0];
        Assert.areEqual('Welcome Grace', captured.getSubject(), 'captured rendered subject');
        Assert.areEqual('Thanks Grace from ' + account.Name, captured.getPlainTextBody(), 'captured rendered body');
        Assert.areEqual('<p>Thanks Grace from ' + account.Name + '</p>', captured.getHtmlBody(), 'captured rendered html');
    }

    @IsTest
    static void unresolvedMergeFieldsRenderBlank() {
        List<Messaging.RenderEmailTemplateBodyResult> results = Messaging.renderEmailTemplate(
            null,
            null,
            new List<String>{ 'Hi {!Contact.FirstName}', 'Missing {!Account.Name} and {!Contact.FirstName}' }
        );
        Assert.areEqual(2, results.size(), 'blank who and what still render each body');
        Assert.isTrue(results[0].getSuccess(), 'missing who still succeeds');
        Assert.areEqual('Hi ', results[0].getMergedBody(), 'missing who renders blank');
        Assert.areEqual('Missing  and ', results[1].getMergedBody(), 'missing who and what render blank');
        Assert.isFalse(results[1].getMergedBody().contains('{!'), 'merge tokens are replaced');
    }

    @IsTest
    static void emptyBodiesReturnNoResults() {
        List<Messaging.RenderEmailTemplateBodyResult> empty = Messaging.renderEmailTemplate(null, null, new List<String>());
        Assert.areEqual(0, empty.size(), 'empty body list returns no results');

        List<Messaging.RenderEmailTemplateBodyResult> missing = Messaging.renderEmailTemplate(null, null, (List<String>) null);
        Assert.areEqual(0, missing.size(), 'null body list returns no results');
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
