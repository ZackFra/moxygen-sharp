@IsTest
private class P2JsonSObjRel {
    @IsTest
    static void check() {
        Contact c = (Contact) JSON.deserialize('{"LastName":"l","Account":{"attributes":{"type":"Account"},"Name":"p"}}', Contact.class);
        Assert.areEqual('p', c.Account.Name, '\'p\' ;; c.Account.Name');
    }
}
