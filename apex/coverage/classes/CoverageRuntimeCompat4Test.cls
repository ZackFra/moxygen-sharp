@IsTest
private class CoverageRuntimeCompat4Test {
    private static final Integer HEX_BASE = HEX_CHARACTERS.length();
    private static final String HEX_CHARACTERS = '0123456789abcdef';

    public static String other(String raw) { return raw; }
    public virtual class Base {}
    public class Hashed extends Base {
        public Integer hashCode() { return 7; }
    }

    public class Holder {
        public Object value { get { return value; } set; }
        public String text() { return 'v = ' + this.value; }
    }

    public class Echo implements HttpCalloutMock {
        public HttpResponse respond(HttpRequest request) {
            HttpResponse response = new HttpResponse();
            response.setBody(request.getEndpoint());
            return response;
        }
    }

    @IsTest
    static void javaRegexClasses() {
        Assert.isTrue(Pattern.matches('^\\p{ASCII}+$', 'abc'));
        Assert.isFalse(Pattern.matches('\\p{Alpha}', 'é'));
        Assert.isTrue(Pattern.matches('\\p{Alpha}[\\p{Alnum}+-.]*', 'a1-.'));
        Assert.isTrue(Pattern.matches('\\p{Cntrl}', '\n'));
        Assert.isTrue(Pattern.matches('\\P{Alpha}', '1'));
        Assert.isTrue(Pattern.matches('\\p{javaLowerCase}\\p{IsAlphabetic}', 'aB'));
        Assert.areEqual('a-b', 'a1b'.replaceAll('\\p{Digit}', '-'));
        Assert.areEqual(2, 'a1b'.split('\\p{Digit}').size());
    }

    @IsTest
    static void jsonIgnoresTrailingContent() {
        Assert.areEqual(12, (Integer) JSON.deserialize('12abc', Integer.class));
        Assert.areEqual('2020', (String) JSON.deserialize('2020-08-27T19:26:30.000Z', String.class));
        Assert.areEqual(1, ((List<Object>) JSON.deserializeUntyped('[1] 2')).size());
        Assert.areEqual('}', ((Map<String, Object>) JSON.deserializeUntyped('{"a":"}"} x')).get('a'));
        Datetime parsed = (Datetime) JSON.deserialize('2020-08-27T19:26:30.000Z', Datetime.class);
        Assert.areEqual(Datetime.newInstanceGmt(2020, 1, 1, 0, 0, 0), parsed);
        Boolean failed = false;
        try { JSON.deserializeUntyped('nullx'); } catch (JSONException e) { failed = true; }
        Assert.isTrue(failed);
    }

    @IsTest
    static void mockSeesCalloutEndpoint() {
        Test.setMock(HttpCalloutMock.class, new Echo());
        HttpRequest request = new HttpRequest();
        request.setEndpoint('callout:NamedCreds/x');
        request.setMethod('GET');
        Assert.areEqual('callout:NamedCreds/x', new Http().send(request).getBody());
    }

    @IsTest
    static void nullArguments() {
        String message;
        try { new Account().get((SObjectField) null); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Argument cannot be null.', message);
        try { Database.query(null); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Argument 1 cannot be null', message);
    }

    @IsTest
    static void partialUpdateWithoutId() {
        Account saved = new Account(Name = 'Saved');
        insert saved;
        List<Database.SaveResult> results = Database.update(new List<Account>{ new Account(), new Account(Id = saved.Id, Name = 'Renamed') }, false);
        Assert.areEqual(2, results.size());
        Assert.isFalse(results[0].isSuccess());
        Assert.areEqual(StatusCode.MISSING_ARGUMENT, results[0].getErrors()[0].getStatusCode());
        Assert.areEqual('Id not specified in an update call', results[0].getErrors()[0].getMessage());
        Assert.isTrue(results[1].isSuccess());
    }

    @IsTest
    static void languageEdges() {
        Assert.areEqual(16, HEX_BASE);
        List<Integer> queue = new List<Integer>{ 400, 500 };
        Integer first = 0;
        Assert.areEqual(400, queue.remove(first));
        Assert.areEqual(500, queue[0]);
        Base b = new Hashed();
        Assert.areEqual(7, b.hashCode());
        Assert.areEqual('v = null', new Holder().text());
        Object raw = '001000000000001';
        Id parsed = (Id) raw;
        Assert.areEqual('001000000000001AAA', String.valueOf(parsed));
        Assert.areEqual(Account.SObjectType, Schema.SObjectType.Account.getSObjectType());
        Assert.areEqual('Full Name', Contact.Name.getDescribe().getLabel());
    }

    @IsTest
    static void recordText() {
        Account a = new Account(Name = 'hello', NumberOfEmployees = 45);
        Assert.areEqual('Account:{Name=hello, NumberOfEmployees=45}', String.valueOf(a));
        Assert.areEqual('(Account:{Name=hello, NumberOfEmployees=45})', String.valueOf(new List<Account>{ a }));
        Contact c = new Contact(Birthdate = Date.newInstance(2020, 1, 2), EmailBouncedDate = Datetime.newInstanceGmt(2020, 1, 2, 3, 4, 5));
        Assert.areEqual('Contact:{Birthdate=2020-01-02 00:00:00, EmailBouncedDate=2020-01-02 03:04:05}', String.valueOf(c));
        Assert.areEqual('Account:{}', String.valueOf(new Account()));
    }

    @IsTest
    static void likeNullAndUserParent() {
        Account blank = new Account(Name = 'a', Site = '');
        insert blank;
        Assert.areEqual('', blank.Site);
        Assert.isNull([SELECT Site FROM Account WHERE Id = :blank.Id].Site);
        String pattern = null;
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Site LIKE :pattern].size());
        Assert.areEqual(0, [SELECT Id FROM Account WHERE Name LIKE :pattern].size());
        CoverageApproval__c row = new CoverageApproval__c(Approver__c = UserInfo.getUserId());
        insert row;
        Assert.isTrue([SELECT RecordId, HasReadAccess FROM UserRecordAccess WHERE UserId = :UserInfo.getUserId() AND RecordId = :UserInfo.getUserId()].HasReadAccess);
        Assert.isFalse([SELECT RecordId, HasDeleteAccess FROM UserRecordAccess WHERE UserId = :UserInfo.getUserId() AND RecordId = :UserInfo.getUserId()].HasDeleteAccess);
        Assert.isNotNull([SELECT Approver__r.Name FROM CoverageApproval__c WHERE Id = :row.Id].Approver__r.Name);
    }

    @IsTest
    static void platformEventFlows() {
        EventBus.publish(new FlowPing__e(Message__c = 'relayed'));
        Test.getEventBus().deliver();
        Assert.areEqual(0, [SELECT COUNT() FROM FlowLog__c WHERE Message__c = 'relayed']);
        Test.getEventBus().deliver();
        Assert.areEqual(1, [SELECT COUNT() FROM FlowLog__c WHERE Message__c = 'relayed']);
    }

    @IsTest
    static void flowTransformMaps() {
        Flow.Interview f = Flow.Interview.createInterview('Cov_Transform', new Map<String, Object>{ 'source' => new List<Account>{ new Account(Name = 'a'), new Account(Name = 'b') } });
        f.start();
        Assert.areEqual(new List<String>{ 'a', 'b' }, (List<String>) f.getVariableValue('names'));
        Assert.areEqual('b', ((List<Contact>) f.getVariableValue('copies'))[1].LastName);
    }

    @IsTest
    static void lineItemPrices() {
        Opportunity deal = new Opportunity(Name = 'o', StageName = 'Prospecting', CloseDate = Date.today());
        insert deal;
        Product2 product = new Product2(Name = 'p');
        insert product;
        PricebookEntry entry = new PricebookEntry(Pricebook2Id = Test.getStandardPricebookId(), Product2Id = product.Id, UnitPrice = 10, IsActive = true);
        insert entry;
        OpportunityLineItem line = new OpportunityLineItem(OpportunityId = deal.Id, PricebookEntryId = entry.Id, Quantity = 2, UnitPrice = 10);
        insert line;
        Assert.areEqual(20, [SELECT TotalPrice FROM OpportunityLineItem WHERE Id = :line.Id].TotalPrice);
        update new OpportunityLineItem(Id = line.Id, TotalPrice = 60);
        Assert.areEqual(30, [SELECT UnitPrice FROM OpportunityLineItem WHERE Id = :line.Id].UnitPrice);
        update new OpportunityLineItem(Id = line.Id, UnitPrice = 5);
        Assert.areEqual(10, [SELECT TotalPrice FROM OpportunityLineItem WHERE Id = :line.Id].TotalPrice);
    }
}
