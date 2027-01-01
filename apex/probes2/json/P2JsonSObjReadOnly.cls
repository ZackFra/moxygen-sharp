@IsTest
private class P2JsonSObjReadOnly {
    @IsTest
    static void check() {
        Account a = (Account) JSON.deserialize('{"Name":"p","CreatedDate":"2020-01-01T00:00:00.000Z"}', Account.class);
        Assert.areEqual(2020, a.CreatedDate.yearGmt(), '2020 ;; a.CreatedDate.yearGmt()');
    }
}
