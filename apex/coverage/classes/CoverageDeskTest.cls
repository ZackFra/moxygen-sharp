@IsTest
private class CoverageDeskTest {
    @TestSetup
    static void setupDesk() {
        insert new Account(Name = 'SetupDesk');
    }

    @IsTest
    static void triggerDefaultsAndFollowsInsert() {
        Account created = CoverageDesk.createAccount(null);
        Assert.areEqual('Unnamed', [SELECT Name FROM Account WHERE Id = :created.Id].Name, 'before insert default');
        List<Task> tasks = [SELECT Id, Subject, WhatId FROM Task WHERE WhatId = :created.Id];
        Assert.areEqual(1, tasks.size(), 'after insert task');
        Assert.areEqual('Created Unnamed', tasks[0].Subject, 'task subject');
    }

    @IsTest
    static void triggerRejectsName() {
        Boolean failed = false;
        try {
            CoverageDesk.createAccount('Reject');
        } catch (DmlException error) {
            failed = true;
        }
        Assert.isTrue(failed, 'addError stops insert');
        Assert.areEqual(0, [SELECT Id FROM Account WHERE Name = 'Reject'].size(), 'record rolled back');
    }

    @IsTest
    static void triggerSeesPreviousName() {
        Account created = CoverageDesk.createAccount('Acme');
        created = [SELECT Name, Description FROM Account WHERE Id = :created.Id];
        created.Description = 'Changed';
        update created;
        Account unchanged = [SELECT Description FROM Account WHERE Id = :created.Id];
        Assert.areEqual('Unchanged', unchanged.Description, 'same name keeps description');

        created.Name = 'Beta';
        created.Description = 'Renamed';
        update created;
        Account renamed = [SELECT Name, Description FROM Account WHERE Id = :created.Id];
        Assert.areEqual('Renamed', renamed.Description, 'rename keeps caller description');
    }

    @IsTest
    static void deleteTriggerWritesTask() {
        Account created = CoverageDesk.createAccount('Gone');
        delete created;
        Assert.areEqual(1, [SELECT Id FROM Task WHERE Subject = 'Deleted Gone Triggered'].size(), 'after delete task');
    }

    @IsTest
    static void customInvoiceRoundTrip() {
        Invoice__c invoice = CoverageDesk.createInvoice('Open', 25);
        Invoice__c found = [SELECT Id, Name, Status__c, Amount__c FROM Invoice__c WHERE Id = :invoice.Id];
        Assert.areEqual('Open', found.Status__c, 'status');
        Assert.areEqual(25, found.Amount__c, 'amount');
        found.Status__c = 'Paid';
        update found;
        Invoice__c paid = [SELECT Status__c FROM Invoice__c WHERE Id = :invoice.Id];
        Assert.areEqual('Paid', paid.Status__c, 'updated status');
    }

    @IsTest
    static void calloutUsesMock() {
        Test.setMock(HttpCalloutMock.class, new CoverageCalloutMock());
        Assert.areEqual('coverage:https://example.com/coverage', CoverageDesk.fetchBody(), 'mock body');
    }

    @IsTest
    static void queueableRunsAtStopTest() {
        Test.startTest();
        System.enqueueJob(new CoverageQueueable());
        Assert.areEqual(0, [SELECT Id FROM Account WHERE Name = 'Queued Triggered'].size(), 'queued work waits');
        Test.stopTest();
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Name = 'Queued Triggered'].size(), 'queueable inserted');
    }

    @IsTest
    static void batchUpdatesAccounts() {
        CoverageDesk.createAccount('Batch');
        Test.startTest();
        Database.executeBatch(new CoverageBatch());
        Test.stopTest();
        Account updated = [SELECT Phone FROM Account WHERE Name = 'Batch Triggered'];
        Assert.areEqual('Batched', updated.Phone, 'batch execute');
        Assert.areEqual(1, [SELECT Id FROM Task WHERE Subject = 'Batch finished'].size(), 'batch finish');
    }

    @IsTest
    static void savepointRollsBackInsert() {
        Savepoint checkpoint = Database.setSavepoint();
        insert new Account(Name = 'Temp');
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Name = 'Temp Triggered'].size(), 'inserted');
        Database.rollback(checkpoint);
        Assert.areEqual(0, [SELECT Id FROM Account WHERE Name = 'Temp Triggered'].size(), 'rolled back');
    }

    @IsTest
    static void digestIsStable() {
        Assert.areEqual(CoverageDesk.digest('apex'), CoverageDesk.digest('apex'), 'same digest');
        Assert.areNotEqual(CoverageDesk.digest('apex'), CoverageDesk.digest('other'), 'different digest');
        Assert.areEqual(64, CoverageDesk.digest('apex').length(), 'sha-256 hex');
    }

    @IsTest
    static void futureRunsAtStopTest() {
        CoverageDesk.createAccount('Later');
        Test.startTest();
        CoverageFuture.renameAccount('Later Triggered');
        Account before = [SELECT Phone FROM Account WHERE Name = 'Later Triggered'];
        Assert.areEqual(null, before.Phone, 'future waits');
        Test.stopTest();
        Account after = [SELECT Phone FROM Account WHERE Name = 'Later Triggered'];
        Assert.areEqual('Future', after.Phone, 'future ran');
    }

    @IsTest
    static void scheduledJobRunsAtStopTest() {
        Test.startTest();
        System.schedule('Nightly coverage', '0 0 0 * * ?', new CoverageScheduler());
        Test.stopTest();
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Name = 'Scheduled Triggered'].size(), 'scheduled insert');
    }

    @IsTest
    static void emailIsCaptured() {
        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setSubject('Coverage');
        mail.setPlainTextBody('Body');
        mail.setToAddresses(new String[] { 'user@example.com' });
        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        Assert.isTrue(results[0].isSuccess(), 'send succeeded');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'one email');
        Assert.areEqual('Coverage', Messaging.sentEmails()[0].getSubject(), 'subject');
    }

    @IsTest
    static void standardFieldsAndEscaping() {
        Account account = new Account(Name = 'Fields', BillingCity = 'Oakland', Industry = 'Tech');
        insert account;
        Account found = [SELECT BillingCity, Industry FROM Account WHERE Id = :account.Id];
        Assert.areEqual('Oakland', found.BillingCity, 'billing city');
        Assert.areEqual('Tech', found.Industry, 'industry');
        Assert.areEqual('\\\'', String.escapeSingleQuotes('\''), 'escaped quote');
        Assert.areEqual('00D000000000001', UserInfo.getOrganizationId().to15(), 'org id');
    }

    @IsTest
    static void createdDateCanBeFixed() {
        Account account = CoverageDesk.createAccount('Dated');
        Datetime created = Datetime.newInstance(2024, 1, 2, 3, 4, 5);
        Test.setCreatedDate(account.Id, created);
        Account found = [SELECT CreatedDate FROM Account WHERE Id = :account.Id];
        Assert.areEqual(created, found.CreatedDate, 'created date');
    }

    @IsTest
    static void soslFindsAccountByName() {
        CoverageDesk.createAccount('FindMe');
        List<List<SObject>> found = [FIND 'FindMe' IN NAME FIELDS RETURNING Account(Id, Name)];
        Assert.areEqual(1, found[0].size(), 'sosl hit');
        Assert.areEqual('FindMe Triggered', ((Account) found[0][0]).Name, 'sosl name');
    }

    @IsTest
    static void customSettingAndFieldDescribe() {
        CoverageSetting__c setting = new CoverageSetting__c();
        setting.Name = 'Org';
        setting.Flag__c = 'On';
        insert setting;
        Assert.areEqual('On', CoverageSetting__c.getInstance().Flag__c, 'setting value');
        Assert.areEqual('Industry', Account.Industry.getDescribe().getName(), 'field token');
        Assert.isTrue(JSON.serializePretty(setting).contains('Flag__c'), 'pretty json');
        Assert.areEqual('/apex/Home', new PageReference('/apex/Home').getUrl(), 'page url');
    }

    @IsTest
    static void timezoneAndLimitsAreReadable() {
        Assert.areEqual('GMT', UserInfo.getTimeZone().getID(), 'timezone');
        Assert.isTrue(Limits.getLimitQueries() > 0, 'query limit');
        Assert.isTrue(Limits.getLimitCpuTime() > 0, 'cpu limit');
    }

    @IsTest
    static void setupDataIsVisible() {
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Name = 'SetupDesk Triggered'].size(), 'test setup');
    }

    @IsTest
    static void decimalJsonLabelsAndMetadata() {
        Assert.areEqual(1.24, CoverageDesk.scaled(1.235), 'half up scale');
        Assert.areEqual('Ada', CoverageDesk.parsedName('{"name":"Ada"}'), 'json parser');
        Assert.areEqual('Hello coverage', CoverageDesk.greeting(), 'custom label');
        Assert.areEqual('On', CoverageDesk.metadataFlag(), 'custom metadata');
        Assert.areEqual('00042', '42'.leftPad(5, '0'), 'left pad');
        Assert.areEqual('&lt;x&gt;', '<x>'.escapeHtml4(), 'html escape');
        Assert.areEqual(null, ApexPages.currentPage().getUrl(), 'current page');
        Assert.isTrue(Limits.getLimitAsyncCalls() > 0, 'async limit');
        Assert.areEqual('moxygen-sharp.my.salesforce.com', Url.getOrgDomainUrl().getHost(), 'org domain');
    }

    @IsTest
    static void platformEventAndCrypto() {
        CoverageDesk.publish('Event coverage');
        Test.getEventBus().deliver();
        Assert.areEqual(1, [SELECT Id FROM Task WHERE Subject = 'Event coverage'].size(), 'event trigger');
        Blob key = Crypto.generateAesKey(128);
        Blob packed = Crypto.encryptWithManagedIV('AES128', key, Blob.valueOf('secret'));
        Assert.areEqual('secret', Crypto.decryptWithManagedIV('AES128', key, packed).toString(), 'managed iv');
        Assert.isNotNull(UUID.randomUUID().toString(), 'uuid');
    }

    @IsTest
    static void loadDataAndFixedSearch() {
        Test.loadData(Account.SObjectType, 'CoverageAccounts');
        Account loaded = [SELECT Id, Industry FROM Account WHERE Name = 'Loaded Triggered'];
        Assert.areEqual('Tech', loaded.Industry, 'loaded industry');
        Test.setFixedSearchResults(new List<Id>{ loaded.Id });
        List<List<SObject>> found = [FIND 'ignored' IN ALL FIELDS RETURNING Account(Id)];
        Assert.areEqual(1, found[0].size(), 'fixed search');
        Account master = CoverageDesk.createAccount('Master');
        Account duplicate = CoverageDesk.createAccount('Duplicate');
        Database.merge(master, duplicate);
        Assert.areEqual(0, [SELECT Id FROM Account WHERE Id = :duplicate.Id].size(), 'merged duplicate');
    }

    @IsTest
    static void describeCloneAndUpsert() {
        List<Schema.PicklistEntry> industries = Account.Industry.getDescribe().getPicklistValues();
        Assert.isTrue(industries.size() > 0, 'industry picklist');
        Account source = CoverageDesk.createAccount('Clone');
        Account copy = source.clone(false, true, false, false);
        Assert.areEqual(null, copy.Id, 'clone drops id');
        Assert.areEqual('Clone', copy.Name, 'clone keeps name');
        Map<Id, Account> byId = new Map<Id, Account>(new List<Account>{ source });
        Assert.areEqual(source.Id, byId.get(source.Id).Id, 'map from list');
        CoverageDesk.upsertInvoice('EXT-1', 'Open');
        CoverageDesk.upsertInvoice('EXT-1', 'Paid');
        Assert.areEqual(1, [SELECT Id FROM Invoice__c WHERE ExternalId__c = 'EXT-1'].size(), 'external id upsert');
        Invoice__c paid = [SELECT Status__c FROM Invoice__c WHERE ExternalId__c = 'EXT-1'];
        Assert.areEqual('Paid', paid.Status__c, 'upsert updated');
        Assert.areEqual(1, [SELECT Id FROM Account WITH USER_MODE WHERE Id = :source.Id].size(), 'user mode query');
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Id = :source.Id FOR UPDATE].size(), 'for update');
        Assert.isNotNull(Test.getStandardPricebookId(), 'pricebook');
        Approval.ProcessSubmitRequest request = new Approval.ProcessSubmitRequest();
        request.setObjectId(source.Id);
        Assert.isTrue(Approval.process(request).isSuccess(), 'approval submit');
        Assert.areEqual('A', new SelectOption('a', 'A').getLabel(), 'select option');
        Assert.areEqual(source.Id, new ApexPages.StandardController(source).getId(), 'standard controller');
    }

    @IsTest
    static void undeleteFilesAndLeadConvert() {
        Account account = CoverageDesk.createAccount('Restore');
        delete account;
        undelete account;
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Id = :account.Id].size(), 'undeleted');
        Attachment file = new Attachment(Name = 'note.txt', ParentId = account.Id, Body = Blob.valueOf('hi'));
        insert file;
        Assert.areEqual(1, [SELECT Id FROM Attachment WHERE ParentId = :account.Id].size(), 'attachment');
        Lead lead = new Lead(LastName = 'Ng', Company = 'Desk');
        insert lead;
        Database.LeadConvert convert = new Database.LeadConvert();
        convert.setLeadId(lead.Id);
        convert.setConvertedStatus('Closed - Converted');
        convert.setDoNotCreateOpportunity(true);
        Database.LeadConvertResult converted = Database.convertLead(convert);
        Assert.isTrue(converted.isSuccess(), 'lead converted');
        Assert.isNotNull(converted.getAccountId(), 'account created');
        Assert.areEqual('/apex/home', Page.Home.getUrl(), 'visualforce page');
        Assert.areEqual('mid', 'pre[mid]post'.substringBetween('[', ']'), 'between');
        Assert.areEqual(1.50, (3.0).divide(2, 2), 'divide');
        RestContext.response = new RestResponse();
        RestContext.response.statusCode = 201;
        Assert.areEqual(201, RestContext.response.statusCode, 'rest status');
    }

    @IsTest
    static void aggregatesDocumentsAndXml() {
        Account account = CoverageDesk.createAccount('Totals');
        account.RecordTypeId = '012000000000000AAA';
        List<AggregateResult> totals = [SELECT COUNT(Id) total FROM Account WHERE Name = 'Totals Triggered'];
        Assert.areEqual(1, totals.size(), 'aggregate rows');
        Assert.areEqual(1, totals[0].get('total'), 'aggregate count');
        ContentVersion version = new ContentVersion(Title = 'Doc', PathOnClient = 'Doc.txt', VersionData = Blob.valueOf('hi'));
        insert version;
        Assert.isNotNull(version.Id, 'content version');
        Assert.areEqual('ContentDocument', ContentDocument.SObjectType.getDescribe().getName(), 'content document');
        Dom.Document doc = new Dom.Document();
        doc.load('<root><child>x</child></root>');
        Assert.areEqual('x', doc.getRootElement().getChildElement('child', null).getText(), 'xml text');
        Messaging.EmailFileAttachment attach = new Messaging.EmailFileAttachment();
        attach.setFileName('a.txt');
        attach.setBody(Blob.valueOf('hi'));
        Assert.areEqual('a.txt', attach.getFileName(), 'email attachment');
        Continuation chain = new Continuation(40);
        Assert.areEqual('Continuation-1', chain.addHttpRequest(new HttpRequest()), 'continuation');
        CoverageStub stub = (CoverageStub) Test.createStub(CoverageStub.class, new CoverageStubProvider());
        Assert.areEqual('pong desk', stub.ping('desk'), 'stub reply');
    }

    @IsTest
    static void pricebookLinesAndFileLinks() {
        Account account = CoverageDesk.createAccount('Lines');
        Product2 product = new Product2(Name = 'Widget', IsActive = true, ProductCode = 'W1');
        insert product;
        Pricebook2 book = new Pricebook2(Name = 'Coverage Book', IsActive = true);
        insert book;
        insert new PricebookEntry(Pricebook2Id = Test.getStandardPricebookId(), Product2Id = product.Id, UnitPrice = 25, IsActive = true);
        PricebookEntry entry = new PricebookEntry(Pricebook2Id = book.Id, Product2Id = product.Id, UnitPrice = 25, IsActive = true);
        insert entry;
        Opportunity opportunity = new Opportunity(Name = 'Lines Deal', StageName = 'Prospecting', CloseDate = Date.today(), AccountId = account.Id, Pricebook2Id = book.Id);
        insert opportunity;
        OpportunityLineItem line = new OpportunityLineItem(OpportunityId = opportunity.Id, PricebookEntryId = entry.Id, Quantity = 2, UnitPrice = 25);
        insert line;
        OpportunityLineItem stored = [SELECT Quantity, UnitPrice FROM OpportunityLineItem WHERE Id = :line.Id];
        Assert.areEqual(2, stored.Quantity, 'line quantity');
        Assert.areEqual(25, stored.UnitPrice, 'line price');
        ContentDocument document = new ContentDocument(Title = 'Quote');
        insert document;
        ContentDocumentLink link = new ContentDocumentLink(ContentDocumentId = document.Id, LinkedEntityId = account.Id, ShareType = 'V');
        insert link;
        Assert.areEqual(1, [SELECT Id FROM ContentDocumentLink WHERE LinkedEntityId = :account.Id].size(), 'file link');
    }

    @IsTest
    static void ordersNotesAndStandardPricebook() {
        Id standardId = Test.getStandardPricebookId();
        Pricebook2 standard = [SELECT Id, IsStandard FROM Pricebook2 WHERE Id = :standardId];
        Assert.areEqual(true, standard.IsStandard, 'standard price book');
        Assert.areEqual('Master', Account.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName().get('Master').getName(), 'master record type');
        Account account = CoverageDesk.createAccount('Orders');
        Product2 product = new Product2(Name = 'Order Widget', IsActive = true);
        insert product;
        PricebookEntry entry = new PricebookEntry(Pricebook2Id = standard.Id, Product2Id = product.Id, UnitPrice = 10, IsActive = true);
        insert entry;
        Order salesOrder = new Order(AccountId = account.Id, Status = 'Draft', EffectiveDate = Date.today(), Pricebook2Id = standard.Id);
        insert salesOrder;
        OrderItem item = new OrderItem(OrderId = salesOrder.Id, PricebookEntryId = entry.Id, Quantity = 3, UnitPrice = 10);
        insert item;
        OrderItem stored = [SELECT Quantity FROM OrderItem WHERE Id = :item.Id];
        Assert.areEqual(3, stored.Quantity, 'order quantity');
        Case supportCase = new Case(Subject = 'Help', Status = 'New', AccountId = account.Id);
        insert supportCase;
        insert new CaseComment(ParentId = supportCase.Id, CommentBody = 'Looking');
        insert new Note(Title = 'Desk note', Body = 'Noted', ParentId = account.Id);
        insert new FeedItem(ParentId = account.Id, Body = 'Posted', Type = 'TextPost');
        Assert.areEqual(1, [SELECT Id FROM CaseComment WHERE ParentId = :supportCase.Id].size(), 'case comment');
        Assert.areEqual(1, [SELECT Id FROM Note WHERE ParentId = :account.Id].size(), 'note');
        Assert.areEqual(1, [SELECT Id FROM FeedItem WHERE ParentId = :account.Id].size(), 'feed item');
    }
}

