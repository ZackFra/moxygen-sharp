@IsTest
private class CoverageWide20MTest {
    static String save(SObject r) {
        Database.SaveResult res = r.Id == null ? Database.insert(r, false) : Database.update(r, false);
        return res.isSuccess() ? 'ok' : res.getErrors()[0].getStatusCode() + ': ' + res.getErrors()[0].getMessage();
    }

    static Account acct() {
        Account a = new Account(Name = 'Rules');
        insert a;
        return a;
    }

    static Opportunity opp() {
        Opportunity o = new Opportunity(Name = 'Rules', StageName = 'Prospecting', CloseDate = Date.newInstance(2030, 5, 5));
        insert o;
        return o;
    }

    @IsTest static void datesAndNumbersHaveRanges() {
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION: Birthdate: invalid date: Thu Dec 31 00:00:00 GMT 1699', save(new Contact(LastName = 'x', Birthdate = Date.newInstance(1699, 12, 31))));
        Assert.areEqual('ok', save(new Contact(LastName = 'x', Birthdate = Date.newInstance(1700, 1, 1))));
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION: Due Date Time: invalid date: Mon Jan 01 10:05:06 GMT 4001', save(new Event(StartDateTime = Datetime.newInstanceGmt(4001, 1, 1, 10, 5, 6), DurationInMinutes = 30)));
        Assert.areEqual('NUMBER_OUTSIDE_VALID_RANGE: Annual Revenue: value outside of valid range on numeric field: 1234567890123456789', save(new Account(Name = 'x', AnnualRevenue = Decimal.valueOf('1234567890123456789'))));
        Assert.areEqual('NUMBER_OUTSIDE_VALID_RANGE: Billing Latitude: value outside of valid range on numeric field: 91', save(new Account(Name = 'x', BillingLatitude = 91, BillingLongitude = 0)));
        Assert.areEqual('NUMBER_OUTSIDE_VALID_RANGE: Probability (%): value outside of valid range on numeric field: 1000', save(new Opportunity(Name = 'x', StageName = 'Prospecting', CloseDate = Date.today(), Probability = 1000)));
    }

    @IsTest static void contractsAndOrdersStartAsDrafts() {
        Account a = acct();
        Assert.isTrue(save(new Contract(AccountId = a.Id, Status = 'Activated')).startsWith('FAILED_ACTIVATION'));
        Assert.isTrue(save(new Order(AccountId = a.Id, EffectiveDate = Date.today(), Status = 'Activated')).startsWith('FAILED_ACTIVATION'));
        Order o = new Order(AccountId = a.Id, EffectiveDate = Date.today(), Status = 'Draft');
        insert o;
        Assert.areEqual('FAILED_ACTIVATION: An order must have at least one product.', save(new Order(Id = o.Id, Status = 'Activated')));
        Contract c = new Contract(AccountId = a.Id, StartDate = Date.newInstance(2030, 1, 31), ContractTerm = 1);
        Contract d = new Contract(AccountId = a.Id, StartDate = Date.newInstance(2030, 1, 15), ContractTerm = 1);
        insert new List<Contract>{ c, d };
        Assert.areEqual(Date.newInstance(2030, 2, 28), [SELECT EndDate FROM Contract WHERE Id = :c.Id].EndDate);
        Assert.areEqual(Date.newInstance(2030, 2, 14), [SELECT EndDate FROM Contract WHERE Id = :d.Id].EndDate);
    }

    @IsTest static void recordsNeedTheirLinks() {
        Account a = acct();
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION: Every asset needs an account, a contact, or both.', save(new Asset(Name = 'x')));
        Assert.areEqual('REQUIRED_FIELD_MISSING: Required fields are missing: [AccountId, ContactId]', save(new AccountContactRole()));
        Assert.areEqual('REQUIRED_FIELD_MISSING: Required fields are missing: [FolderId, Name]', save(new Document()));
        Assert.areEqual('REQUIRED_FIELD_MISSING: Required fields are missing: [AccountToId]', save(new AccountPartner(AccountFromId = a.Id)));
        Case k = new Case();
        insert k;
        Case j = new Case(ParentId = k.Id);
        insert j;
        Assert.areEqual('CIRCULAR_DEPENDENCY: This case is parented by a case that is also its child.', save(new Case(Id = k.Id, ParentId = j.Id)));
    }

    @IsTest static void lineItemsNeedPrices() {
        Opportunity o = opp();
        Product2 p = new Product2(Name = 'p20', IsActive = true);
        insert p;
        Pricebook2 b = new Pricebook2(Name = 'b20');
        insert b;
        Assert.areEqual('STANDARD_PRICE_NOT_DEFINED: Before creating a custom price, create a standard price.', save(new PricebookEntry(Pricebook2Id = b.Id, Product2Id = p.Id, UnitPrice = 1)));
        PricebookEntry pe = new PricebookEntry(Pricebook2Id = Test.getStandardPricebookId(), Product2Id = p.Id, UnitPrice = 10, IsActive = true);
        insert pe;
        Assert.areEqual('ok', save(new PricebookEntry(Pricebook2Id = b.Id, Product2Id = p.Id, UnitPrice = 1)));
        Assert.isTrue(save(new OpportunityLineItem(OpportunityId = o.Id, Quantity = 1, UnitPrice = 1)).startsWith('FIELD_INTEGRITY_EXCEPTION'));
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION: field integrity exception: Quantity (quantity must be nonzero)', save(new OpportunityLineItem(OpportunityId = o.Id, PricebookEntryId = pe.Id, Quantity = 0, UnitPrice = 1)));
    }

    @IsTest static void addressesAndApiNames() {
        Assert.areEqual('INVALID_EMAIL_ADDRESS: Email Address: invalid email address: nope', save(new Case(SuppliedEmail = 'nope')));
        Assert.areEqual('INVALID_EMAIL_ADDRESS: bad is not a valid email address.', save(new EmailMessage(Subject = 's', ToAddress = 'a@b.com; bad')));
        Assert.areEqual('INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST: Status: bad value for restricted picklist field: 9', save(new EmailMessage(Subject = 's', Status = '9')));
        Assert.areEqual('INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST: Type: bad value for restricted picklist field: Bogus', save(new Group(Name = 'g20', Type = 'Bogus')));
        Assert.isTrue(save(new UserRole(Name = 'r20', DeveloperName = 'a__b')).contains('The User Role API Name'));
    }

    @IsTest static void moreDefaults() {
        EmailMessage m = new EmailMessage(Subject = 's', FromAddress = 'c@d.com');
        insert m;
        m = [SELECT Status, ValidatedFromAddress FROM EmailMessage WHERE Id = :m.Id];
        Assert.areEqual('5', m.Status);
        Assert.areEqual('c@d.com', m.ValidatedFromAddress);
        Account a = acct();
        a = [SELECT CleanStatus, PhotoUrl FROM Account WHERE Id = :a.Id];
        Assert.areEqual('Pending', a.CleanStatus);
        Assert.areEqual('/services/images/photo/' + a.Id, a.PhotoUrl);
        Opportunity o = opp();
        update new Opportunity(Id = o.Id, CloseDate = Date.newInstance(2030, 5, 20));
        update new Opportunity(Id = o.Id, CloseDate = Date.newInstance(2030, 7, 5));
        Assert.areEqual(1, [SELECT PushCount FROM Opportunity WHERE Id = :o.Id].PushCount);
    }
}
