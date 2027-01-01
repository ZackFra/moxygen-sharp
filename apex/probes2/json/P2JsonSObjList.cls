@IsTest
private class P2JsonSObjList {
    @IsTest
    static void check() {
        List<Account> l = (List<Account>) JSON.deserialize('[{"Name":"a"},{"Name":"b"}]', List<Account>.class);
        Assert.areEqual('b', l[1].Name, '\'b\' ;; l[1].Name');
    }
}
