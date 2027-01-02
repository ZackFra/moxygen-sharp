@IsTest
private class CoverageWide10CTest {
    class Priced {
        Decimal price;
        Integer count;
    }

    @IsTest
    static void stringSearchIsOrdinal() {
        String bom = String.fromCharArray(new List<Integer>{ 65279 });
        Assert.isFalse('abc'.startsWith(bom));
        Assert.isFalse('abc'.endsWith(bom));
        Assert.isTrue((bom + 'abc').startsWith(bom));
        Assert.areEqual(-1, 'abc'.indexOf(bom));
        Assert.areEqual('abc', 'abc'.removeStart(bom));
        Assert.areEqual('abc', 'abc'.removeEnd(bom));
        Assert.areEqual('abc', 'abc'.substringBefore(bom));
        Assert.areEqual('', 'abc'.substringAfter(bom));
        Assert.areEqual('abc', 'abc'.substringBeforeLast(bom));
        Assert.areEqual('', 'abc'.substringAfterLast(bom));
    }

    static String jsonError(String body, Type t) {
        try {
            JSON.deserialize(body, t);
        } catch (JSONException e) {
            return e.getMessage();
        }
        return 'parsed';
    }

    @IsTest
    static void jsonConversionErrorsAreJsonExceptions() {
        Assert.isTrue(jsonError('{"price":"cheap"}', Priced.class).startsWith('Character c is neither a decimal digit number'));
        Assert.isTrue(jsonError('{"count":"cheap"}', Priced.class).startsWith('For input string: "cheap"'));
        Assert.isTrue(jsonError('["99999999999"]', List<Integer>.class).startsWith('For input string: "99999999999"'));
        Assert.isTrue(jsonError('["cheap"]', List<Boolean>.class).startsWith('Illegal value for boolean: cheap'));
        Priced p = (Priced) JSON.deserialize('{"price":"1e3","count":"7"}', Priced.class);
        Assert.areEqual(1000, p.price);
        Assert.areEqual(7, p.count);
    }

    @IsTest
    static void runningUserMatchesUserTypeFilter() {
        Id me = UserInfo.getUserId();
        List<User> users = [SELECT u.Name FROM User u WHERE u.UserType = 'Standard' AND u.Id = :me];
        Assert.areEqual(1, users.size());
    }

    @IsTest
    static void standardTextLengthsAreEnforced() {
        Database.SaveResult r = Database.insert(new Case(Subject = 'x'.repeat(300)), false);
        Assert.isFalse(r.isSuccess());
        Assert.areEqual(StatusCode.STRING_TOO_LONG, r.getErrors()[0].getStatusCode());
        Assert.isTrue(r.getErrors()[0].getMessage().startsWith('Subject: data value too large: '));
        Assert.isFalse(Database.insert(new Contact(LastName = 'a', Title = 'x'.repeat(129)), false).isSuccess());
        Assert.isTrue(Database.insert(new Case(Subject = 'x'.repeat(255)), false).isSuccess());
    }

    @IsTest
    static void customLookupsNeedAnExistingRecord() {
        Database.SaveResult r = Database.insert(new CoverageNode__c(Name = 'n', Acct__c = '001000000000000AAA'), false);
        Assert.isFalse(r.isSuccess());
        Assert.areEqual(StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, r.getErrors()[0].getStatusCode());
        Account a = new Account(Name = 'a');
        insert a;
        CoverageNode__c node = new CoverageNode__c(Name = 'n', Acct__c = a.Id);
        insert node;
        Assert.isFalse(Database.update(new CoverageNode__c(Id = node.Id, Acct__c = '001000000000001AAA'), false).isSuccess());
    }

    @IsTest
    static void foreignRecordTypeIsRejected() {
        Id foreign = [SELECT Id FROM RecordType WHERE SobjectType = 'Account' AND DeveloperName = 'Business'].Id;
        Id own = [SELECT Id FROM RecordType WHERE SobjectType = 'Filter7Target__c' AND DeveloperName = 'Gold'].Id;
        Database.SaveResult r = Database.insert(new Filter7Target__c(Name = 't', RecordTypeId = foreign), false);
        Assert.isFalse(r.isSuccess());
        Assert.areEqual(StatusCode.INVALID_CROSS_REFERENCE_KEY, r.getErrors()[0].getStatusCode());
        Assert.isTrue(Database.insert(new Filter7Target__c(Name = 't', RecordTypeId = own), false).isSuccess());
    }

    @IsTest
    static void nameIsRejectedOnNamelessObjects() {
        for (String o : new List<String>{ 'Case', 'ContentVersion', 'Task' }) {
            String message = '';
            try {
                Database.query('SELECT Name FROM ' + o);
            } catch (QueryException e) {
                message = e.getMessage();
            }
            Assert.isTrue(message.startsWith('No such column \'Name\' on entity \'' + o + '\''), message);
        }
        Assert.areEqual(0, Database.query('SELECT Name FROM Contract').size());
    }

    @IsTest
    static void conversionIsOneDmlStatement() {
        List<Lead> leads = new List<Lead>{ new Lead(LastName = 'a', Company = 'a'), new Lead(LastName = 'b', Company = 'b') };
        insert leads;
        Account existing = new Account(Name = 'existing');
        insert existing;
        List<Database.LeadConvert> requests = new List<Database.LeadConvert>();
        for (Lead l : leads) {
            Database.LeadConvert c = new Database.LeadConvert();
            c.setLeadId(l.Id);
            c.setAccountId(existing.Id);
            c.setConvertedStatus('Closed - Converted');
            requests.add(c);
        }
        Integer statements = Limits.getDmlStatements();
        Integer rows = Limits.getDmlRows();
        Database.convertLead(requests);
        Assert.areEqual(statements + 1, Limits.getDmlStatements());
        Assert.areEqual(rows + 2, Limits.getDmlRows());
    }

    @IsTest
    static void dependentsBlockAccountDeletion() {
        Account a = new Account(Name = 'Acme');
        Account b = new Account(Name = 'Other');
        Account c = new Account(Name = 'Free');
        insert new List<Account>{ a, b, c };
        Contract k = new Contract(AccountId = a.Id, Status = 'Draft');
        insert k;
        k.Status = 'Activated';
        update k;
        insert new Case(AccountId = b.Id, Subject = 'S1');
        insert new Contract(AccountId = c.Id, Status = 'Draft');
        List<Database.DeleteResult> r = Database.delete(new List<Account>{ a, b, c }, false);
        Assert.isFalse(r[0].isSuccess());
        Assert.areEqual(StatusCode.DELETE_FAILED, r[0].getErrors()[0].getStatusCode());
        Assert.isTrue(r[0].getErrors()[0].getMessage().contains('active contracts'));
        Assert.isTrue(r[1].getErrors()[0].getMessage().contains('following cases'));
        Assert.isTrue(r[2].isSuccess());
    }

    @IsTest
    static void emailToMissingRecipientFails() {
        Messaging.SingleEmailMessage m = new Messaging.SingleEmailMessage();
        m.setTargetObjectId('003000000000001');
        m.setSubject('s');
        m.setPlainTextBody('b');
        String message = '';
        try {
            Messaging.sendEmail(new List<Messaging.SingleEmailMessage>{ m }, true);
        } catch (EmailException e) {
            message = e.getMessage();
        }
        Assert.isTrue(message.contains('INVALID_CROSS_REFERENCE_KEY'), message);
    }
}
