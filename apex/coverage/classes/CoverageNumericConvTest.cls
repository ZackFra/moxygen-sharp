@IsTest
private class CoverageNumericConvTest {
    class Holder { Double lat; Decimal amount; }

    static Double half(Double v) { return v / 2; }
    static Double echo(Double v) { return v; }

    @IsTest
    static void mixedMathArguments() {
        Long big = 5000L;
        Long offset = 1000L;
        Assert.areEqual(4000L, Math.max(0, big - offset));
        Assert.areEqual(4L, Math.min(10, (big - offset) / 1000));
        Decimal trust = 90.5;
        Decimal delta = 15;
        Assert.areEqual(100, Math.max(0, Math.min(100, trust + delta)));
        Assert.areEqual(89.5, Math.max(0, trust - 1));
        Double d = 2.5;
        Assert.areEqual(3.5, Math.max(1, d + 1));
        Assert.areEqual(3, Math.round(d + 0.2));
        Assert.areEqual(2, Math.mod(big + 2, 4));
    }

    @IsTest
    static void doubleAndDecimalConversions() {
        Account a = new Account(Name = 'n', BillingLatitude = 12.5);
        a.AnnualRevenue = half(9);
        Assert.areEqual(4.5, a.AnnualRevenue);
        a.AnnualRevenue = Double.valueOf('7.25');
        Assert.areEqual(7.25, a.AnnualRevenue);

        Map<String, Double> byName = new Map<String, Double>{ 'x' => 0.25, 'y' => 1.5 };
        Assert.areEqual(0.25, byName.get('x'));
        byName.put('z', a.AnnualRevenue);
        a.AnnualRevenue = byName.get('y');
        Assert.areEqual(1.5, a.AnnualRevenue);

        Holder h = new Holder();
        h.lat = a.BillingLatitude;
        Assert.areEqual(12.5, h.lat);
        h.amount = 3.5;
        Assert.areEqual(12.5, echo(h.lat));
        Double pi = Math.PI + 0.0;
        Assert.isTrue(pi > 3.14 && pi < 3.15);
        Double none = null;
        a.AnnualRevenue = none;
        Assert.isNull(a.AnnualRevenue);
    }

    @IsTest
    static void mixedComparisons() {
        Double approx = 15.1;
        Assert.isTrue(Math.abs(approx - 15.086) < 0.15);
        Assert.isTrue(Math.abs(approx) > 0.0000000001);
        Assert.isTrue(0.5 <= Math.abs(approx));
        Map<String, Object> m = new Map<String, Object>{ 'v' => 0.3 };
        Assert.isTrue(Math.abs(((Decimal) m.get('v')).doubleValue() - 0.3) < 0.000000001);
        Assert.isTrue(Math.abs((Double) m.get('v') - (-0.2)) > 0.49);
    }

    @IsTest
    static void checkboxConversions() {
        CoverageApproval__c row = new CoverageApproval__c(Flag__c = true);
        CampaignMemberStatus status = new CampaignMemberStatus(HasResponded = row.Flag__c);
        Assert.isTrue(status.HasResponded);
        row.Flag__c = false;
        status.IsDefault = row.Flag__c;
        Assert.isFalse(status.IsDefault);
        Account a = new Account(Name = 'flag');
        insert a;
        Boolean readable = false;
        if ([SELECT RecordId, HasReadAccess FROM UserRecordAccess WHERE UserId = :UserInfo.getUserId() AND RecordId = :a.Id].HasReadAccess) readable = true;
        Assert.isTrue(readable);
    }

    @IsTest
    static void longModuloStaysIntegral() {
        Long v = 100000001L;
        Integer two = 2;
        Assert.areEqual('1', String.valueOf(Math.mod(v, 2)));
        Assert.areEqual('1', String.valueOf(Math.mod(v, two)));
        Assert.areEqual('0', String.valueOf(Math.mod(v, v)));
        Assert.areEqual('0', String.valueOf(Math.mod(4, v * 0 + 2)));
    }
}
