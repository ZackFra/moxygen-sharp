@IsTest
private class CoverageWide17MTest {
    static String send(Messaging.Email e) {
        Messaging.SendEmailResult[] r = Messaging.sendEmail(new List<Messaging.Email>{ e }, false);
        if (r[0].isSuccess()) return 'ok';
        Messaging.SendEmailError err = r[0].getErrors()[0];
        return err.getStatusCode() + '|' + err.getMessage() + '|' + err.getFields();
    }

    static Messaging.SingleEmailMessage mail(String address) {
        Messaging.SingleEmailMessage e = new Messaging.SingleEmailMessage();
        e.setToAddresses(new List<String>{ address });
        e.setPlainTextBody('b');
        return e;
    }

    @IsTest
    static void blobText() {
        Blob b = Blob.valueOf('ab');
        Assert.areEqual('Blob[2]', '' + b);
        Assert.areEqual('Blob[2]', String.valueOf(b));
        Assert.areEqual('(Blob[2])', '' + new List<Blob>{ b });
        Assert.areEqual('Blob[2]', String.format('{0}', new List<Object>{ b }));
        Assert.areEqual('core.filemanager.ByteBlobValue@fe2', String.join(new List<Blob>{ b }, ','));
        Assert.areEqual('ab', ((Object) b).toString());
        Assert.areEqual(4066, System.hashCode(b));
        Assert.areEqual(802, System.hashCode(EncodingUtil.convertFromHex('ff80')));
        try {
            Blob.valueOf(null);
            Assert.fail('null blob');
        } catch (NullPointerException e) {
            Assert.areEqual('Argument cannot be null.', e.getMessage());
        }
        try {
            Crypto.generateMac('hmacSHA1', b, Blob.valueOf(''));
            Assert.fail('empty key');
        } catch (SecurityException e) {
            Assert.areEqual('Empty key', e.getMessage());
        }
    }

    @IsTest
    static void messageProperties() {
        Messaging.SingleEmailMessage e = new Messaging.SingleEmailMessage();
        Assert.isNull(e.getToAddresses());
        Assert.isNull(e.getFileAttachments());
        Assert.isTrue(e.toString().startsWith('Messaging.SingleEmailMessage[getBccAddresses=null;'));
        List<String> l = new List<String>{ 'a@b.co' };
        e.setToAddresses(l);
        l.add('c@d.co');
        Assert.areEqual(1, e.getToAddresses().size());
        e.setOptOutPolicy('filter');
        Assert.areEqual('FILTER', e.getOptOutPolicy());
        e.setEmailPriority('high');
        Assert.areEqual('High', e.getEmailPriority());
        e.setWhatId('001000000000001');
        Assert.areEqual('001000000000001AAA', e.getWhatId());
        try {
            e.setOptOutPolicy('nope');
            Assert.fail('bad policy');
        } catch (HandledException x) {
            Assert.areEqual('Invalid value nope for property optOutPolicy', x.getMessage());
        }
        try {
            e.setTargetObjectId('bad');
            Assert.fail('bad id');
        } catch (StringException x) {
            Assert.areEqual('Invalid id: bad', x.getMessage());
        }
        e.setFileAttachments(new List<Messaging.EmailFileAttachment>{ new Messaging.EmailFileAttachment() });
        Assert.areEqual(1, e.getFileAttachments().size());
        Assert.areEqual('Messaging.MassEmailMessage[getDescription=Mass Email (API);getTargetObjectIds=null;getTemplateId=null;getWhatIds=null;]', new Messaging.MassEmailMessage().toString());
    }

    @IsTest
    static void sendValidation() {
        Messaging.SingleEmailMessage e = new Messaging.SingleEmailMessage();
        e.setToAddresses(new List<String>{ 'a@example.com' });
        Assert.areEqual('REQUIRED_FIELD_MISSING|Email body is required.|()', send(e));
        Assert.areEqual('ok', send(mail(' a.b+c@d-e.co.uk ')));
        Assert.areEqual('INVALID_EMAIL_ADDRESS|Email address is invalid: a@b|(toAddresses, a@b)', send(mail('a@b')));
        Assert.areEqual('INVALID_EMAIL_ADDRESS|One or more email addresses failed validation|()', send(mail('N <a@b.com>')));
        Assert.areEqual('INVALID_ID_FIELD|ID is invalid or you do not have access to the record.|(toAddresses, 003000000000001)', send(mail('003000000000001')));
    }

    @IsTest
    static void sendReferences() {
        Messaging.SingleEmailMessage e = mail('a@example.com');
        e.setReplyTo('bad');
        Assert.areEqual('INVALID_EMAIL_ADDRESS|Invalid replyTo address: bad|()', send(e));
        e = mail('a@example.com');
        e.setTargetObjectId(UserInfo.getUserId());
        Assert.areEqual('INVALID_SAVE_AS_ACTIVITY_FLAG|saveAsActivity must be false when sending mail to users.|(saveAsActivity, true)', send(e));
        e = mail('a@example.com');
        e.setFileAttachments(new List<Messaging.EmailFileAttachment>{ new Messaging.EmailFileAttachment() });
        Assert.areEqual('REQUIRED_FIELD_MISSING|No body supplied for the file attachment.|(fileAttachments)', send(e));
        Messaging.MassEmailMessage m = new Messaging.MassEmailMessage();
        m.setTargetObjectIds(new List<Id>{ '003000000000001' });
        Assert.areEqual('REQUIRED_FIELD_MISSING|Missing template id.|()', send(m));
        try {
            Messaging.sendEmail(new List<Messaging.Email>{ mail('a@example.com'), m });
            Assert.fail('mass without template');
        } catch (EmailException x) {
            Assert.areEqual('SendEmail failed. First exception on row 1; first error: REQUIRED_FIELD_MISSING, Missing template id.: []', x.getMessage());
            Assert.areEqual(1, x.getNumDml());
            Assert.areEqual(1, x.getDmlIndex(0));
            Assert.areEqual('REQUIRED_FIELD_MISSING', x.getDmlStatusCode(0));
            Assert.areEqual('Missing template id.', x.getDmlMessage(0));
        }
    }

    @IsTest
    static void mergeFormulas() {
        Account a = new Account(Name = 'Acme', NumberOfEmployees = 5000);
        insert a;
        Contact c = new Contact(LastName = 'Lee', AccountId = a.Id, Birthdate = Date.newInstance(2000, 1, 2));
        insert c;
        List<Messaging.RenderEmailTemplateBodyResult> r = Messaging.renderEmailTemplate(c.Id, a.Id, new List<String>{
            '{!UPPER(Contact.LastName)} {!1+2} {!ISBLANK(Contact.FirstName)} {!$User.Id != null} {!IF(true, \'y\', \'n\')}',
            '{!Contact.HasOptedOutOfEmail}|{!Account.NumberOfEmployees}|{!Contact.Birthdate}|{!recipient.LastName}|{!Contact.Account.Name}',
            '[{!1/0}]'
        });
        Assert.areEqual('LEE 3 true true y', r[0].getMergedBody());
        Assert.isNull(r[0].getErrors());
        Assert.areEqual('0|5,000|1/2/2000||', r[1].getMergedBody());
        Assert.isFalse(r[2].getSuccess());
        Assert.areEqual('EMAIL_TEMPLATE_MERGEFIELD_ERROR', r[2].getErrors()[0].getStatusCode());
        Assert.areEqual(3, r[2].getErrors()[0].getOffset());
        try {
            Messaging.renderStoredEmailTemplate('00X000000000001', null, null);
            Assert.fail('missing template');
        } catch (EmailTemplateRenderException x) {
            Assert.areEqual('INVALID_CROSS_REFERENCE_KEY: invalid cross reference id ', x.getMessage());
        }
    }
}
