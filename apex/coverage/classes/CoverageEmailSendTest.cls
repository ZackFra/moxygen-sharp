@IsTest
private class CoverageEmailSendTest {
    @IsTest
    static void treatBodiesAsTemplateMergesWhoAndWhat() {
        Account account = new Account(Name = 'Send Desk');
        insert account;
        Contact contact = new Contact(Email = 'person1@example.com', FirstName = 'Ada', LastName = 'Lovelace', AccountId = account.Id);
        insert contact;
        account = [SELECT Id, Name FROM Account WHERE Id = :account.Id];

        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setTargetObjectId(contact.Id);
        mail.setWhatId(account.Id);
        mail.setTreatBodiesAsTemplate(true);
        mail.setSaveAsActivity(false);
        mail.setSubject('Hello {!Contact.FirstName}');
        mail.setPlainTextBody('Account {!Account.Name} for {!Contact.FirstName}');
        mail.setHtmlBody('<p>Hi {!Contact.FirstName}</p>');

        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        Assert.isTrue(results[0].isSuccess(), 'template body send succeeded');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'merged email captured');

        Messaging.SingleEmailMessage captured = Messaging.sentEmails()[0];
        Assert.areEqual('Hello Ada', captured.getSubject(), 'merged subject');
        Assert.areEqual('Account ' + account.Name + ' for Ada', captured.getPlainTextBody(), 'merged body');
        Assert.areEqual('<p>Hi Ada</p>', captured.getHtmlBody(), 'merged html');
    }

    @IsTest
    static void treatBodiesAsTemplateLeavesPlainBodiesAloneWhenFalse() {
        Contact contact = new Contact(Email = 'person2@example.com', FirstName = 'Grace', LastName = 'Hopper');
        insert contact;

        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setTargetObjectId(contact.Id);
        mail.setTreatBodiesAsTemplate(false);
        mail.setSaveAsActivity(false);
        mail.setSubject('Hello {!Contact.FirstName}');
        mail.setPlainTextBody('Still {!Contact.FirstName}');

        Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        Messaging.SingleEmailMessage captured = Messaging.sentEmails()[0];
        Assert.areEqual('Hello {!Contact.FirstName}', captured.getSubject(), 'subject stays literal');
        Assert.areEqual('Still {!Contact.FirstName}', captured.getPlainTextBody(), 'body stays literal');
    }

    @IsTest
    static void defaultOptOutPolicySendsToOptedOutContact() {
        Contact contact = new Contact(Email = 'person101@example.com', LastName = 'Default', HasOptedOutOfEmail = true);
        insert contact;

        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setTargetObjectId(contact.Id);
        mail.setSubject('Default policy');
        mail.setPlainTextBody('SEND ignores opt out');
        mail.setSaveAsActivity(false);

        Assert.areEqual('SEND', mail.getOptOutPolicy(), 'default policy is SEND');
        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail }, false);
        Assert.isTrue(results[0].isSuccess(), 'SEND delivers to opted-out contact');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'SEND captured the email');
    }

    @IsTest
    static void rejectAndFilterFailWhenTargetOptedOut() {
        Contact contact = new Contact(Email = 'person102@example.com', LastName = 'Opted', HasOptedOutOfEmail = true);
        insert contact;
        Lead lead = new Lead(Email = 'person103@example.com', LastName = 'Opted', Company = 'Lead Co', HasOptedOutOfEmail = true);
        insert lead;

        Messaging.SingleEmailMessage rejectMail = new Messaging.SingleEmailMessage();
        rejectMail.setTargetObjectId(contact.Id);
        rejectMail.setOptOutPolicy('REJECT');
        rejectMail.setSubject('Reject');
        rejectMail.setPlainTextBody('Should fail');
        rejectMail.setSaveAsActivity(false);

        Messaging.SendEmailResult[] rejectResults = Messaging.sendEmail(
            new Messaging.SingleEmailMessage[] { rejectMail },
            false
        );
        Assert.isFalse(rejectResults[0].isSuccess(), 'REJECT fails for opted-out contact');
        Assert.areEqual(1, rejectResults[0].getErrors().size(), 'REJECT returns an error');
        Assert.areEqual('EMAIL_OPTED_OUT', rejectResults[0].getErrors()[0].getStatusCode(), 'REJECT status code');
        Assert.isTrue(
            rejectResults[0].getErrors()[0].getMessage().contains('opted-out'),
            'REJECT message names opt out'
        );
        Assert.areEqual(contact.Id, rejectResults[0].getErrors()[0].getTargetObjectId(), 'REJECT target id');
        Assert.areEqual(0, Messaging.sentEmails().size(), 'REJECT does not capture');

        Messaging.SingleEmailMessage filterMail = new Messaging.SingleEmailMessage();
        filterMail.setTargetObjectId(lead.Id);
        filterMail.setOptOutPolicy('FILTER');
        filterMail.setSubject('Filter');
        filterMail.setPlainTextBody('Should fail');
        filterMail.setSaveAsActivity(false);

        Messaging.SendEmailResult[] filterResults = Messaging.sendEmail(
            new Messaging.SingleEmailMessage[] { filterMail },
            false
        );
        Assert.isFalse(filterResults[0].isSuccess(), 'FILTER fails for opted-out lead');
        Assert.areEqual('EMAIL_OPTED_OUT', filterResults[0].getErrors()[0].getStatusCode(), 'FILTER status code');
        Assert.areEqual(0, Messaging.sentEmails().size(), 'FILTER does not capture');
    }

    @IsTest
    static void saveAsActivityInsertsTaskForContactAndLead() {
        Account account = new Account(Name = 'Activity Desk');
        insert account;
        Contact contact = new Contact(Email = 'person3@example.com', LastName = 'Activity', AccountId = account.Id);
        insert contact;
        Lead lead = new Lead(Email = 'person4@example.com', LastName = 'Activity', Company = 'Lead Co');
        insert lead;

        Messaging.SingleEmailMessage contactMail = new Messaging.SingleEmailMessage();
        contactMail.setTargetObjectId(contact.Id);
        contactMail.setWhatId(account.Id);
        contactMail.setSubject('Contact activity');
        contactMail.setPlainTextBody('Saved for contact');
        contactMail.setSaveAsActivity(true);
        Messaging.sendEmail(new Messaging.SingleEmailMessage[] { contactMail });

        List<Task> contactTasks = [
            SELECT Id, WhoId, WhatId, Subject, Status, Description
            FROM Task
            WHERE WhoId = :contact.Id
        ];
        Assert.areEqual(1, contactTasks.size(), 'contact email saved as activity');
        Assert.areEqual(contact.Id, contactTasks[0].WhoId, 'contact task who id');
        Assert.areEqual(account.Id, contactTasks[0].WhatId, 'contact task what id');
        Assert.areEqual('Email: Contact activity', contactTasks[0].Subject, 'contact task subject');
        Assert.areEqual('Completed', contactTasks[0].Status, 'contact task status');
        Assert.areEqual('Saved for contact', contactTasks[0].Description, 'contact task body');

        Messaging.SingleEmailMessage leadMail = new Messaging.SingleEmailMessage();
        leadMail.setTargetObjectId(lead.Id);
        leadMail.setSubject('Lead activity');
        leadMail.setPlainTextBody('Saved for lead');
        Messaging.sendEmail(new Messaging.SingleEmailMessage[] { leadMail });

        List<Task> leadTasks = [SELECT Id, WhoId, Subject FROM Task WHERE WhoId = :lead.Id];
        Assert.areEqual(1, leadTasks.size(), 'lead email saved as activity by default');
        Assert.areEqual('Email: Lead activity', leadTasks[0].Subject, 'lead task subject');
    }

    @IsTest
    static void saveAsActivityFalseInsertsNoTask() {
        Contact contact = new Contact(Email = 'person5@example.com', LastName = 'No Activity');
        insert contact;

        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setTargetObjectId(contact.Id);
        mail.setSubject('No activity');
        mail.setPlainTextBody('Do not save');
        mail.setSaveAsActivity(false);
        Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });

        Assert.areEqual(1, Messaging.sentEmails().size(), 'email still captured');
        Assert.areEqual(0, [SELECT Id FROM Task WHERE WhoId = :contact.Id].size(), 'no task when save as activity is false');
    }

    @IsTest
    static void customHeadersRoundTripThroughSend() {
        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        Assert.isNull(mail.getCustomHeaders(), 'custom headers default to null');

        Map<String, String> headers = new Map<String, String>();
        headers.put('X-SFDC-X-Coverage', 'send');
        headers.put('Trace', 'abc');
        mail.setCustomHeaders(headers);
        mail.setToAddresses(new String[] { 'headers@example.com' });
        mail.setSubject('Headers');
        mail.setPlainTextBody('Header body');
        mail.setSaveAsActivity(false);

        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        Assert.isTrue(results[0].isSuccess(), 'header send succeeded');

        Map<String, String> captured = Messaging.sentEmails()[0].getCustomHeaders();
        Assert.areEqual('send', captured.get('X-SFDC-X-Coverage'), 'prefixed header kept');
        Assert.areEqual('abc', captured.get('X-SFDC-X-Trace'), 'missing prefix is added');
        Assert.isFalse(captured.containsKey('Trace'), 'unprefixed header name is not stored');
    }
}
