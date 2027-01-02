@IsTest
private class CoverageWide3CompatTest {
    public class Echo implements Process.Plugin {
        public Process.PluginDescribeResult describe() {
            Process.PluginDescribeResult r = new Process.PluginDescribeResult();
            r.name = 'Echo';
            r.inputParameters = new List<Process.PluginDescribeResult.InputParameter>{
                new Process.PluginDescribeResult.InputParameter('in', 'Input', Process.PluginDescribeResult.ParameterType.STRING, true)
            };
            r.outputParameters = new List<Process.PluginDescribeResult.OutputParameter>{
                new Process.PluginDescribeResult.OutputParameter('out', Process.PluginDescribeResult.ParameterType.Boolean)
            };
            return r;
        }
        public Process.PluginResult invoke(Process.PluginRequest request) {
            return new Process.PluginResult(new Map<String, Object>{ 'out' => request.inputParameters.get('in') });
        }
    }

    @IsTest static void flowPlugin() {
        Echo e = new Echo();
        Assert.areEqual(1, e.describe().OutputParameters.size());
        Process.PluginResult r = e.invoke(new Process.PluginRequest(new Map<String, Object>{ 'in' => true }));
        Assert.areEqual(true, r.outputParameters.get('out'));
    }

    @IsTest static void casing() {
        Assert.areEqual('hi', CoverageCasedHELPER.make().greet());
        CoverageMeta__mdt meta = new CoverageMeta__mdt(label = 'One');
        meta.developerName = 'One';
        Assert.areEqual('One', meta.label);
        Assert.areEqual('One', meta.DeveloperName);
        Schema.DescribeSObjectResult sObjectType = Account.SObjectType.getDescribe();
        Assert.areEqual('Account', sObjectType.getName());
        Assert.isTrue(sObjectType.fields.getMap().containsKey('name'));
    }

    @IsTest static void parentFields() {
        CoverageNode__c parent = new CoverageNode__c(Key__c = 'p', Lit__c = true);
        insert parent;
        CoverageNode__c child = new CoverageNode__c(Key__c = 'c', Up__c = parent.Id);
        insert child;
        CoverageNode__c found = [SELECT Up__r.Key__c, Up__r.Lit__c FROM CoverageNode__c WHERE Id = :child.Id];
        Assert.areEqual('p', found.Up__r.key__c);
        Boolean lit = false;
        if (found.Up__r.Lit__c) lit = true;
        Assert.isTrue(lit);
    }

    //NUM(string)
    @IsTest static void numbers() {
        Long rest = Math.mod(Crypto.getRandomLong(), 1000);
        Assert.isTrue(rest < 1000);
        Map<String, Object> args = new Map<String, Object>{ 'a' => 0.0, 'b' => 4.0 };
        Assert.areEqual(1.0, Math.atan2((Decimal)args.get('a'), (Decimal)args.get('b')) + 1);
        Assert.areEqual('b', 'abc'.substring(((Decimal)args.get('b')).intValue() - 3, 2));
        Decimal one = 1;
        RoundingMode mode = RoundingMode.HALF_UP;
        Assert.areEqual(0.5, one.divide(Math.exp(0) * 2, 2, mode));
    }

    @IsTest static void fileSizes() {
        Account a = new Account(Name = 'Files');
        insert a;
        insert new Attachment(ParentId = a.Id, Name = 'a.txt', Body = Blob.valueOf('hello'));
        Assert.areEqual(5, [SELECT BodyLength FROM Attachment].BodyLength);
        insert new ContentVersion(Title = 'v', PathOnClient = 'v.txt', VersionData = Blob.valueOf('abc'));
        ContentVersion v = [SELECT ContentSize, ContentDocument.ContentSize, ContentDocument.ContentModifiedDate FROM ContentVersion];
        Assert.areEqual(3, v.ContentSize);
        Assert.isNotNull(v.ContentDocument.ContentModifiedDate);
        Assert.areEqual(3, v.ContentDocument.ContentSize);
    }

    @IsTest static void usersAndPermissions() {
        Profile p = [SELECT Id FROM Profile WHERE PermissionsManageUsers = true LIMIT 1];
        User u = new User(LastName = 'Wide', Alias = 'wide3', Email = 'wide3@example.com',
            Username = 'wide3.tester@example.com', TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US',
            EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = p.Id);
        insert u;
        Assert.isTrue([SELECT IsActive FROM User WHERE Id = :u.Id].IsActive);
    }

    @IsTest static void nestedSemiJoin() {
        Account a = new Account(Name = 'Joined');
        insert a;
        insert new Contact(LastName = 'Kid', AccountId = a.Id);
        Assert.areEqual(1, Database.query('SELECT Id FROM Contact WHERE AccountId IN (SELECT Id FROM Account WHERE Id != null AND ( Name LIKE \'Join%\' ) )').size());
    }

    @IsTest static void distance() {
        Account near = new Account(Name = 'Near', BillingLatitude = 48.9, BillingLongitude = 2.3);
        Account mid = new Account(Name = 'Mid', BillingLatitude = 49.2, BillingLongitude = 2.3);
        Account far = new Account(Name = 'Far', BillingLatitude = 40.0, BillingLongitude = 2.3);
        insert new List<Account>{ far, mid, near };
        Assert.areEqual(0, Location.newInstance(near.BillingLatitude, near.BillingLongitude).getDistance(Location.newInstance(near.BillingLatitude, near.BillingLongitude), 'km'));
        Decimal lat = 48.9;
        Decimal lon = 2.3;
        List<Account> found = [SELECT Name FROM Account WHERE DISTANCE(BillingAddress, GEOLOCATION(:lat, :lon), 'km') < 100 ORDER BY DISTANCE(BillingAddress, GEOLOCATION(:lat, :lon), 'km') ASC LIMIT 5];
        Assert.areEqual(2, found.size());
        Assert.areEqual(near.Id, found[0].Id);
    }

    @IsTest static void loadDataKeys() {
        List<SObject> parents = Test.loadData(Account.SObjectType, 'Wide3Accounts');
        List<SObject> kids = Test.loadData(Contact.SObjectType, 'Wide3Contacts');
        Assert.areEqual(parents[0].Id, [SELECT AccountId FROM Contact WHERE Id = :kids[0].Id].AccountId);
    }

    @IsTest static void widenedMapValues() {
        Map<String, Object> args = new Map<String, Object>{ 'd' => Date.newInstance(2021, 1, 23), 'n' => 5 };
        Assert.isTrue(args.get('d') instanceof Datetime);
        Assert.areEqual('23-01-2021', ((Datetime)args.get('d')).formatGmt('dd-MM-yyyy'));
        Assert.isTrue(args.get('n') instanceof Decimal);
    }

    @IsTest static void runAsUnsavedUser() {
        Profile p = [SELECT Id FROM Profile WHERE PermissionsManageUsers = false AND UserLicense.Name = 'Salesforce' AND Name = 'Minimum Access - Salesforce'];
        User u = new User(LastName = 'Unsaved', Alias = 'unsav', Email = 'unsaved3@example.com',
            Username = 'unsaved3.tester@example.com', TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US',
            EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = p.Id);
        Boolean denied = false;
        System.runAs(u) {
            try { Database.query('SELECT Id FROM Account', AccessLevel.USER_MODE); }
            catch (QueryException e) { denied = true; }
        }
        Assert.isTrue(denied);
    }

    @IsTest static void invalidEmail() {
        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setToAddresses(new List<String>{ 'not-an-email' });
        mail.setSubject('s');
        mail.setPlainTextBody('b');
        Assert.isFalse(Messaging.sendEmail(new List<Messaging.SingleEmailMessage>{ mail }, false)[0].isSuccess());
    }
}
