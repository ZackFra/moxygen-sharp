@IsTest
private class CoverageTypeWideningTest {
    @IsTest
    static void dateIsDatetime() {
        Object d = Date.newInstance(2024, 6, 1);
        Assert.isTrue(d instanceof Datetime);
        Datetime dt = (Datetime) d;
        Assert.areEqual(1717200000000L, dt.getTime());
        Assert.areEqual(2024, ((Datetime) d).yearGmt());
        Map<String, Object> m = new Map<String, Object>{ 'k' => d };
        Assert.areEqual(dt, (Datetime) m.get('k'));
        Object t = Time.newInstance(1, 0, 0, 0);
        Assert.isFalse(t instanceof Datetime);
        Object o = dt;
        Assert.isFalse(o instanceof Date);
    }

    @IsTest
    static void dateComponentsRollOver() {
        Assert.areEqual(Date.newInstance(2025, 1, 1), Date.newInstance(2024, 13, 1));
        Assert.areEqual(Date.newInstance(2023, 12, 1), Date.newInstance(2024, 0, 1));
        Assert.areEqual(Date.newInstance(2024, 3, 1), Date.newInstance(2024, 2, 30));
        Assert.areEqual(Date.newInstance(2024, 2, 29), Date.newInstance(2024, 3, 0));
    }

    @IsTest
    static void numbersWiden() {
        Integer i = 1;
        Long l = 1;
        Decimal d = 1.5;
        Double w = 1.5;
        Object oi = i, ol = l, od = d, ow = w;
        Assert.isTrue(oi instanceof Long && oi instanceof Decimal && oi instanceof Double);
        Assert.isTrue(ol instanceof Decimal && ol instanceof Double);
        Assert.isFalse(ol instanceof Integer);
        Assert.isTrue(od instanceof Double && ow instanceof Decimal);
        Assert.isFalse(od instanceof Long);
        Assert.areEqual(1, (Decimal) oi);
    }
}
