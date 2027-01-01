@IsTest
private class ProbeJsonPretty {
    @IsTest
    static void check() {
        Assert.isTrue(JSON.serializePretty(new Map<String, Integer>{'a' => 1}).contains('\n'), 'isTrue(JSON.serializePretty(new Map<String, Integer>{\'a\' => 1}).contains(\'\\n\'))');
    }
}
