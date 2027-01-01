@IsTest
private class P2LimOrgLimits {
    @IsTest
    static void check() {
        Map<String, System.OrgLimit> m = OrgLimits.getMap();
        Assert.isTrue(m.containsKey('DailyApiRequests'), 'm.containsKey(\'DailyApiRequests\')');
        System.OrgLimit o = m.get('DailyApiRequests');
        Assert.areEqual('DailyApiRequests', o.getName(), '\'DailyApiRequests\' ;; o.getName()');
        Assert.isTrue(o.getLimit() > 0, 'o.getLimit() > 0');
        Assert.isTrue(o.getValue() >= 0, 'o.getValue() >= 0');
        Assert.isTrue(OrgLimits.getAll().size() > 0, 'OrgLimits.getAll().size() > 0');
    }
}
