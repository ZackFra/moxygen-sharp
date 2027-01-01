@IsTest
private class P2DtMapKey {
    @IsTest
    static void check() {
        Map<Date, String> m = new Map<Date, String>{Date.newInstance(2024, 1, 1) => 'x'};
        Assert.areEqual('x', m.get(Date.valueOf('2024-01-01')), '\'x\' ;; m.get(Date.valueOf(\'2024-01-01\'))');
    }
}
