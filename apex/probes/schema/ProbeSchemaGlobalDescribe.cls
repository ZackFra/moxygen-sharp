@IsTest
private class ProbeSchemaGlobalDescribe {
    @IsTest
    static void check() {
        Assert.isTrue(Schema.getGlobalDescribe().containsKey('account'), 'isTrue(Schema.getGlobalDescribe().containsKey(\'account\'))');
    }
}
