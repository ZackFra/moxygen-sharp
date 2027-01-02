@IsTest
private class CoverageWide24DTest {
    static String hex(Blob b) { return EncodingUtil.convertToHex(b); }

    @IsTest
    static void systemMethods() {
        System.OrgLimit l = OrgLimits.getMap().get('DailyApiRequests');
        Assert.areEqual('OrgLimit[DailyApiRequests: consumed ' + l.getValue() + ' of ' + l.getLimit() + ']', String.valueOf(l));
        Request r = Request.getCurrent();
        Assert.areEqual('RequestImpl:[Request.instance=(already output), quiddity=RUNTEST_SYNC, requestId=' + r.getRequestId() + ']', String.valueOf(r));
        Assert.areEqual(2, ApplicationReadWriteMode.values().size());
        Assert.areEqual('RUN_INTEGRATION_TESTS', Quiddity.RUN_INTEGRATION_TESTS.name());
        String message;
        try { System.purgeOldAsyncJobs(null); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Argument 1 cannot be null', message);
        try { System.setPassword(UserInfo.getUserId(), null); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Argument 2 cannot be null', message);
        try { System.debug(null, 'x'); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Argument 1 cannot be null', message);
    }

    @IsTest
    static void urls() {
        Url mail = new Url('mailto:a@b.com?subject=x#f');
        Assert.isNull(mail.getPath());
        Assert.isNull(mail.getQuery());
        Assert.areEqual('a@b.com?subject=x', mail.getFile());
        Assert.areEqual('', mail.getAuthority());
        Url odd = new Url('https://a.com:abc/');
        Assert.areEqual('', odd.getHost());
        Assert.areEqual(-1, odd.getDefaultPort());
        Url base = new Url('https://a.com/p/q?o=1');
        Assert.areEqual('https://a.com/p/?z', new Url(base, '?z').toExternalForm());
        Assert.areEqual('https://a.com/p/q?o=1#z', new Url(base, '#z').toExternalForm());
        Assert.areEqual('https://a.com/../r', new Url(base, '../../r').toExternalForm());
        Assert.areEqual('https://a.com/p', new Url('HTTPS', 'a.com', '/p').toExternalForm());
        String message;
        try { new Url('foo', 'a.com', '/p'); } catch (StringException e) { message = e.getMessage(); }
        Assert.areEqual('unknown protocol: foo', message);
        try { new Url('http://a.com/x#a#b'); } catch (StringException e) { message = e.getMessage(); }
        Assert.areEqual('Illegal character in fragment at index 16: http://a.com/x#a#b', message);
        try { Url.getFileFieldURL('001000000000001', 'x'); } catch (HandledException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid parameter value "x" for parameter "fieldName".', message);
        Assert.areEqual('/x#', new PageReference('/x#').getUrl());
    }

    @IsTest
    static void cryptoAndEncoding() {
        Blob abc = Blob.valueOf('abc');
        Assert.areEqual('23097d223405d8228642a477bda255b32aadbce4bda0b3f7e36c9da7', hex(Crypto.generateDigest('SHA-224', abc)));
        Assert.isTrue(hex(Crypto.generateDigest('SHA-384', abc)).startsWith('cb00753f'));
        Assert.isTrue(hex(Crypto.generateMac('HmacSHA224', abc, Blob.valueOf('k'))).startsWith('73249048'));
        Assert.areEqual(hex(Crypto.generateMac('HmacSHA256', abc, abc)), hex(Crypto.generateMac('HMAC-SHA256', abc, abc)));
        Assert.areEqual('%FE%FF%00%E9+a', EncodingUtil.urlEncode('é a', 'UTF-16'));
        Assert.areEqual('%E9+a%80', EncodingUtil.urlEncode('é a€', 'windows-1252'));
        Assert.areEqual('%00%00%00%E9', EncodingUtil.urlEncode('é', 'UTF-32'));
    }

    @IsTest
    static void zipWriter() {
        Compression.ZipWriter w = new Compression.ZipWriter();
        Compression.ZipEntry e = w.addEntry('a', Blob.valueOf('1'));
        w.setMethod(Compression.Method.STORED);
        Assert.areEqual(Compression.Method.DEFLATED, e.getMethod());
        Assert.areEqual(-1, w.getEntry('a').getCompressedSize());
        Assert.isNull(w.getEntry('zz'));
        Compression.ZipWriter other = new Compression.ZipWriter();
        other.addEntry(new Compression.ZipReader(w.getArchive()).getEntry('a'));
        Assert.isTrue(other.getEntryNames().contains('a'));
    }

    @IsTest
    static void hours() {
        Id i = [SELECT Id FROM BusinessHours WHERE IsDefault = true].Id;
        Datetime d = Datetime.newInstanceGmt(2024, 1, 3, 12, 0, 0);
        Assert.areEqual(1500, BusinessHours.add(i, d, 1500L).getTime() - d.getTime());
        Assert.areEqual(2340, BusinessHours.add(i, d, 10000000000000L).yearGmt());
        String message;
        try { BusinessHours.add(null, d, 1); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Business Hours Id cannot be null', message);
        try { BusinessHours.add(i, d, null); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Interval cannot be null', message);
        try { BusinessHours.diff(i, d, null); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('End date cannot be null', message);
        try { BusinessHours.isWithin('01m000000000099', d); } catch (MathException e) { message = e.getMessage(); }
        Assert.isTrue(message.startsWith('BusinessHours record not found.'));
    }

    @IsTest
    static void email() {
        Messaging.SingleEmailMessage m = new Messaging.SingleEmailMessage();
        String message;
        Boolean unset; try { m.setSaveAsActivity(unset); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Cannot set property saveAsActivity to NULL', message);
        m.setToAddresses(new List<String>{ 'a@example.com' });
        m.setPlainTextBody('b');
        m.setOrgWideEmailAddressId('0D2000000000001');
        m.setSenderDisplayName('x');
        Messaging.SendEmailResult sent = Messaging.sendEmail(new List<Messaging.Email>{ m }, false)[0];
        Assert.areEqual(StatusCode.DUPLICATE_SENDER_DISPLAY_NAME, sent.getErrors()[0].getStatusCode());
        Messaging.MassEmailMessage mass = new Messaging.MassEmailMessage();
        mass.setTargetObjectIds(new List<Id>{ UserInfo.getUserId() });
        mass.setTemplateId('00X000000000001');
        sent = Messaging.sendEmail(new List<Messaging.Email>{ mass }, false)[0];
        Assert.areEqual('saveAsActivity must be false when sending mail to users.', sent.getErrors()[0].getMessage());
        List<Messaging.RenderEmailTemplateBodyResult> r = Messaging.renderEmailTemplate(UserInfo.getUserId(), null, new List<String>{ '{!$User.Id}{!}', null });
        Assert.areEqual(String.valueOf(UserInfo.getUserId()).left(15), r[0].getMergedBody());
        Assert.isNull(r[1].getMergedBody());
    }

    @IsTest
    static void inbound() {
        String raw = 'From: "Bob B" <a@b.c>\r\nTo: c@d.e, "D, E" <e@f.g>\r\nSubject: =?UTF-8?B?w6k=?=\r\n'
            + 'Content-Type: multipart/mixed; boundary=XX\r\n\r\n'
            + '--XX\r\nContent-Type: text/plain; charset=UTF-8\r\nContent-Transfer-Encoding: quoted-printable\r\n\r\ncaf=C3=A9\r\n'
            + '--XX\r\nContent-Type: text/plain\r\nContent-Disposition: attachment; filename=a.txt\r\n\r\natt\r\n'
            + '--XX\r\nContent-Type: application/pdf\r\nContent-Disposition: attachment; filename=b.pdf\r\nContent-Transfer-Encoding: base64\r\n\r\nYWJj\r\n--XX--\r\n';
        Messaging.InboundEmail x = Messaging.extractInboundEmail(Blob.valueOf(raw), false);
        Assert.areEqual('Bob B', x.fromName);
        Assert.areEqual('a@b.c', x.replyTo);
        Assert.areEqual('e@f.g', x.toAddresses[1]);
        Assert.areEqual('é', x.subject);
        Assert.areEqual('café', x.plainTextBody);
        Assert.areEqual('att', x.textAttachments[0].body);
        Assert.areEqual('abc', x.binaryAttachments[0].body.toString());
        Assert.areEqual('application/pdf', x.binaryAttachments[0].mimeTypeSubType);
    }

    @IsTest
    static void approvals() {
        String message;
        try { Approval.process(new List<Approval.ProcessRequest>{ null }); } catch (ListException e) { message = e.getMessage(); }
        Assert.areEqual('DML statement found null SObject at position 0', message);
    }
}
