@IsTest
private class P2EvUuid {
    @IsTest
    static void check() {
        Ping__e e = (Ping__e) Ping__e.SObjectType.newSObject(null, true);
        Assert.isNotNull(e.EventUuid, 'e.EventUuid');
    }
}
