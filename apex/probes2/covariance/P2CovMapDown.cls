@IsTest
private class P2CovMapDown {
    @IsTest
    static void check() {
        Map<String, Object> g = new Map<String, String>{'k' => 'v'};
        Map<String, String> m = (Map<String, String>) g;
        Assert.areEqual('v', m.get('k'), '\'v\' ;; m.get(\'k\')');
    }
}
