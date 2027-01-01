@IsTest
private class P2CfgMdInstance {
    @IsTest
    static void check() {
        Conf__mdt c = Conf__mdt.getInstance('One');
        Assert.areEqual('uno', c.Val__c, '\'uno\' ;; c.Val__c');
        Assert.areEqual('One Label', c.MasterLabel, '\'One Label\' ;; c.MasterLabel');
        Assert.areEqual('One Label', c.Label, '\'One Label\' ;; c.Label');
        Assert.isNull(Conf__mdt.getInstance('Missing'), 'Conf__mdt.getInstance(\'Missing\')');
    }
}
