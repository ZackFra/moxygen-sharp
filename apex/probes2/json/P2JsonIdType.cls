@IsTest
private class P2JsonIdType {
    @IsTest
    static void check() {
        Id i = UserInfo.getUserId();
        Assert.areEqual(i, (Id) JSON.deserialize(JSON.serialize(i), Id.class), 'i ;; (Id) JSON.deserialize(JSON.serialize(i), Id.class)');
    }
}
