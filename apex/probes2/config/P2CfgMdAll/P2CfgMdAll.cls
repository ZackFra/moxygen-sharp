@IsTest
private class P2CfgMdAll {
    @IsTest
    static void check() {
        Map<String, Conf__mdt> m = Conf__mdt.getAll();
        Assert.areEqual(2, m.size(), '2 ;; m.size()');
        Assert.isTrue(m.containsKey('Two'), 'm.containsKey(\'Two\')');
    }
}
