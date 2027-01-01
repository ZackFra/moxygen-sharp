@IsTest
private class P2JsonSObjChildren {
    @IsTest
    static void check() {
        Account a = (Account) JSON.deserialize('{"Name":"p","Contacts":{"totalSize":1,"done":true,"records":[{"attributes":{"type":"Contact"},"LastName":"k"}]}}', Account.class);
        Assert.areEqual('k', a.Contacts[0].LastName, '\'k\' ;; a.Contacts[0].LastName');
    }
}
