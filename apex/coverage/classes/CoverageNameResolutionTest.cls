@IsTest(isParallel=true)
@SuppressWarnings('PMD.ApexUnitTestClassShouldHaveAsserts')
private class CoverageNameResolutionTest {
    private class Echo implements System.Callable {
        public Object call(String action, Map<String, Object> args) { return action; }
    }

    @IsTest(SeeAllData=false)
    @Deprecated
    static void systemQualifiedNames() {
        System.Test.startTest();
        String text = System.JSON.serialize('x');
        System.Test.stopTest();
        System.assertEquals('"x"', text);
        System.LoggingLevel level = System.LoggingLevel.WARN;
        System.assertEquals(LoggingLevel.WARN, level);
        System.Callable echo = new Echo();
        System.assertEquals('a', (String) echo.call('a', null));
        System.List<System.String> items = new System.List<System.String>{ 'one' };
        System.assertEquals(1, items.size());
        System.assertEquals(0, System.Database.countQuery('SELECT COUNT() FROM Account'));
        System.assertEquals(0, CoverageNameHost.countRows());
        System.assertEquals('inner', CoverageNameHost.inner());
    }

    @IsTest
    static void schemaQualifiedObjects() {
        Schema.Account acct = new Schema.Account(Name = 'Acme');
        List<Schema.Account> rows = new List<Schema.Account>{ acct };
        insert rows;
        Schema.SObjectType token = Schema.Account.SObjectType;
        System.assertEquals(Account.SObjectType, token);
        System.assertEquals(Product2.SObjectType, Schema.Product2.SObjectType);
        Schema.SObjectField field = Schema.Account.Industry;
        System.assertEquals('Industry', field.getDescribe().getName());
        System.assertEquals('Industry', Schema.Account.SObjectType.fields.industry.getDescribe().getName());
        System.assertEquals(Account.SObjectType, acct.getSObjectType());
        Schema.Invoice__c invoice = new Schema.Invoice__c();
        System.assertEquals(Invoice__c.SObjectType, invoice.getSObjectType());
    }

    @IsTest
    static void testVisibleAndProperties() {
        CoverageNameHost host = new CoverageNameHost();
        System.assertEquals('secret', host.secret());
        System.assertEquals('child', new CoverageNameChild().secret());
        System.assertEquals(7, CoverageNameHost.shared);
        System.assertEquals('host', host.title);
        System.assertEquals(2, host.itemCount);
    }

    @IsTest
    static void letterCase() {
        contact person = new contact(lastname = 'Doe', email = 'doe@example.com');
        List<contact> people = new List<contact>{ person };
        SObject raw = people[0];
        contact again = (contact) raw;
        System.assert(raw instanceof contact);
        System.assertEquals('Doe', AGAIN.LastName);
        System.assertEquals('hi x', coveragenamehost.GREET('x'));
        CoverageNameHost host = new coveragenamehost();
        System.assertEquals(2, host.ITEMCOUNT);
        System.assertEquals(CoverageNameHost.Shade.DARK, CoverageNameHost.shade.dark);
        String picked;
        switch on CoverageNameHost.Shade.LIGHT {
            when light { picked = 'l'; }
            when DARK { picked = 'd'; }
        }
        System.assertEquals('l', picked);
        switch on TriggerOperation.AFTER_INSERT {
            when BEFORE_INSERT { picked = 'b'; }
            when AFTER_INSERT { picked = 'a'; }
        }
        System.assertEquals('a', picked);
    }

    @IsTest
    static void innerTypesSharingMemberNames() {
        CoverageNameHost.Builder b = CoverageNameHost.builder('one');
        System.assertEquals('one', b.label);
        CoverageNameHost host = new CoverageNameHost();
        System.assertEquals(3, host.Config.size);
        CoverageNameHost.Config c = new CoverageNameHost.Config();
        System.assertEquals(3, c.size);
        c.Id = UserInfo.getUserId();
        System.assertEquals(UserInfo.getUserId(), c.Id);
    }
}
