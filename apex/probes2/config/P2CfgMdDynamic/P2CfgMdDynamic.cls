@IsTest
private class P2CfgMdDynamic {
    @IsTest
    static void check() {
        Assert.areEqual(2, Database.query('SELECT Id FROM Conf__mdt').size(), '2 ;; Database.query(\'SELECT Id FROM Conf__mdt\').size()');
    }
}
