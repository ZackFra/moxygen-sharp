@IsTest
private class CoverageWide4DTest {
    class SoapMock implements WebServiceMock {
        public void doInvoke(Object stub, Object request, Map<String, Object> response, String endpoint, String soapAction, String requestName, String responseNS, String responseName, String responseType) {
            response.put('response_x', endpoint);
        }
    }

    @IsTest
    static void compileForms() {
        Test.setMock(WebServiceMock.class, new SoapMock());
        Map<String, String> response = new Map<String, String>();
        WebServiceCallout.invoke(null, 'req', response, new List<String>{ 'ep', 'act', 'ns', 'Req', 'ns', 'Res', 'T' });
        Assert.areEqual('ep', response.get('response_x'));
        Assert.areEqual('Case', SObjectType.Case.name);
        Assert.areEqual('001', SObjectType.Account.keyPrefix);
        List<String> xs = new List<String>{ 'a' };
        for (String x : xs) {
            String xItem = 'b';
            for (String y : xs) xItem = xItem + y;
            Assert.areEqual('ba', xItem);
        }
        aiplatform.ModelsAPI.createChatGenerations_Request request = new aiplatform.ModelsAPI.createChatGenerations_Request();
        request.modelName = 'm';
        request.body = new aiplatform.ModelsAPI_ChatGenerationsRequest();
        request.body.messages = new List<aiplatform.ModelsAPI_ChatMessageRequest>();
        try {
            aiplatform.ModelsAPI.createChatGenerations_Response r = new aiplatform.ModelsAPI().createChatGenerations(request);
            Assert.fail('unavailable');
        } catch (Exception e) {
            Assert.isTrue(e.getMessage().contains('Models API'));
        }
    }

    @IsTest
    static void orderDerived() {
        Account a = new Account(Name = 'a');
        insert a;
        Product2 p = new Product2(Name = 'p');
        insert p;
        Id book = Test.getStandardPricebookId();
        PricebookEntry e = new PricebookEntry(Pricebook2Id = book, Product2Id = p.Id, UnitPrice = 10, IsActive = true);
        insert e;
        Order o = new Order(AccountId = a.Id, Status = 'Draft', EffectiveDate = Date.today(), Pricebook2Id = book);
        insert o;
        Assert.areEqual('Draft', [SELECT StatusCode FROM Order WHERE Id = :o.Id].StatusCode);
        OrderItem i = new OrderItem(OrderId = o.Id, PricebookEntryId = e.Id, Quantity = 3, UnitPrice = 10);
        insert i;
        Assert.areEqual(30, [SELECT TotalAmount FROM Order WHERE Id = :o.Id].TotalAmount);
        delete i;
        Assert.areEqual(0, [SELECT TotalAmount FROM Order WHERE Id = :o.Id].TotalAmount);
    }

    class Holder { public HttpRequest req = new HttpRequest(); }
    class Job implements Queueable {
        public Holder h;
        public transient HttpRequest skip = new HttpRequest();
        public void execute(QueueableContext c) {}
    }
    @IsTest
    static void primitives() {
        Long range = 1000000;
        Assert.areEqual('697600', String.valueOf(Math.abs(Math.mod(Crypto.getRandomLong() * 0 - 1697600L, range))));
        Assert.areEqual('697600', String.valueOf(Math.abs(Math.mod(-1697600L, range))));
        Datetime d = Datetime.newInstanceGmt(2024, 1, 1, 25, 0, 61);
        Assert.areEqual(2, d.dayGmt());
        Assert.areEqual(1, d.hourGmt());
        Assert.areEqual(1, d.minuteGmt());
        Assert.areEqual(1, d.secondGmt());
        Assert.areEqual(31, Datetime.newInstanceGmt(2024, 1, 1, -1, 0, 0).dayGmt());
        Job j = new Job();
        j.h = new Holder();
        Test.startTest();
        try { System.enqueueJob(j); Assert.fail('x'); } catch (SerializationException e) {}
        Assert.areEqual(1, Limits.getQueueableJobs());
        j.h = null;
        System.enqueueJob(j);
        Assert.areEqual(2, Limits.getQueueableJobs());
        Test.stopTest();
    }

    @IsTest
    static void describes() {
        Assert.areEqual(128, Contact.Title.getDescribe().getLength());
        Assert.isFalse(Contact.Name.getDescribe().isUpdateable());
        Assert.isFalse(Lead.Status.getDescribe().isNillable());
        Assert.areEqual('Apex Class', ApexClass.SObjectType.getDescribe().getLabel());
        StaticResource r = [SELECT SystemModstamp, ContentType FROM StaticResource WHERE Name = 'CoverageWide4DFolder'];
        Assert.isNotNull(r.SystemModstamp);
        Assert.areEqual('application/zip', r.ContentType);
        PermissionSet ps = new PermissionSet(Name = 'W4D', Label = 'W4D');
        insert ps;
        try {
            insert new SetupEntityAccess(ParentId = ps.Id, SetupEntityId = '0xI000000000001AAA');
            Assert.fail('missing app');
        } catch (DmlException e) {}
    }

    class Ref { public Id ref; }
    @IsTest
    static void values() {
        Assert.isTrue('123'.isNumeric());
        Assert.isFalse('-5'.isNumeric());
        Assert.isFalse('1.5'.isNumeric());
        try { JSON.deserialize('{"ref":"x"}', Ref.class); Assert.fail('bad id'); } catch (JSONException e) {}
        Task t = new Task(Subject = 's', Status = 'Not Started');
        insert t;
        Assert.isFalse([SELECT IsClosed FROM Task WHERE Id = :t.Id].IsClosed);
        update new Task(Id = t.Id, Status = 'Completed');
        Assert.isTrue([SELECT IsClosed FROM Task WHERE Id = :t.Id].IsClosed);
        Account a = new Account(Name = 'a');
        insert a;
        Contact c = new Contact(LastName = 'c', AccountId = a.Id);
        insert c;
        Case k = new Case(ContactId = c.Id);
        insert k;
        Assert.areEqual(a.Id, [SELECT AccountId FROM Case WHERE Id = :k.Id].AccountId);
    }
//END
}
