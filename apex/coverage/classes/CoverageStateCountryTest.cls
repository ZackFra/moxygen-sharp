@IsTest
private class CoverageStateCountryTest {
    static Account load(Id id) {
        return [SELECT BillingCountry, BillingCountryCode, BillingState, BillingStateCode FROM Account WHERE Id = :id];
    }

    @IsTest
    static void describeValues() {
        Schema.DescribeFieldResult country = Account.BillingCountryCode.getDescribe();
        Map<String, String> labels = new Map<String, String>();
        for (Schema.PicklistEntry e : country.getPicklistValues()) labels.put(e.getValue(), e.getLabel());
        Assert.areEqual('United States', labels.get('US'));
        Assert.areEqual('Coverage', labels.get('XC'));
        Assert.isFalse(labels.containsKey('AQ'));
        Assert.isTrue(country.isRestrictedPicklist());
        Schema.DescribeFieldResult state = Order.BillingStateCode.getDescribe();
        Assert.isTrue(state.isDependentPicklist());
        Assert.areEqual('BillingCountryCode', state.getController().getDescribe().getName());
        Integer wa = 0;
        for (Schema.PicklistEntry e : state.getPicklistValues()) {
            if (e.getValue() == 'WA') {
                wa++;
                Map<String, Object> raw = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(e));
                Assert.isNotNull(raw.get('validFor'));
            }
        }
        Assert.areEqual(2, wa);
    }

    @IsTest
    static void syncsCodeAndName() {
        Account a = new Account(Name = 'a', BillingCountryCode = 'US', BillingStateCode = 'WA');
        insert a;
        Account got = load(a.Id);
        Assert.areEqual('United States', got.BillingCountry);
        Assert.areEqual('Washington', got.BillingState);
        update new Account(Id = a.Id, BillingState = 'Oregon');
        Assert.areEqual('OR', load(a.Id).BillingStateCode);
        got = load(a.Id);
        got.BillingCountryCode = 'AU';
        got.BillingStateCode = 'WA';
        update got;
        got = load(a.Id);
        Assert.areEqual('Australia', got.BillingCountry);
        Assert.areEqual('Western Australia', got.BillingState);
        update new Account(Id = a.Id, BillingCountryCode = null, BillingStateCode = null);
        got = load(a.Id);
        Assert.isNull(got.BillingCountry);
        Assert.isNull(got.BillingState);
        Lead l = new Lead(LastName = 'l', Company = 'c', Country = 'Coverage Land', State = 'North');
        insert l;
        l = [SELECT CountryCode, StateCode FROM Lead WHERE Id = :l.Id];
        Assert.areEqual('XC', l.CountryCode);
        Assert.areEqual('NO', l.StateCode);
    }

    @IsTest
    static void validatesDependency() {
        List<Database.SaveResult> r = Database.insert(new List<Account>{
            new Account(Name = 'a', BillingCountryCode = 'ZZ'),
            new Account(Name = 'b', BillingCountryCode = 'US', BillingStateCode = 'ON'),
            new Account(Name = 'c', BillingStateCode = 'CA'),
            new Account(Name = 'd', BillingCountry = 'Nowhere'),
            new Account(Name = 'e', BillingCountryCode = 'CA', BillingStateCode = 'ON')
        }, false);
        for (Integer i = 0; i < 4; i++) {
            Assert.isFalse(r[i].isSuccess());
            Assert.areEqual(StatusCode.FIELD_INTEGRITY_EXCEPTION, r[i].getErrors()[0].getStatusCode());
        }
        Assert.isTrue(r[4].isSuccess());
        Assert.isFalse(Database.update(new Account(Id = r[4].getId(), BillingCountryCode = 'US'), false).isSuccess());
    }
}
