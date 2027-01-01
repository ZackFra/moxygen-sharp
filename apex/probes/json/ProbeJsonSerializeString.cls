@IsTest
private class ProbeJsonSerializeString {
    @IsTest
    static void check() {
        Assert.areEqual('"hi"', JSON.serialize('hi'), 'areEqual(\'"hi"\', JSON.serialize(\'hi\'))');
        Assert.areEqual('null', JSON.serialize(null), 'areEqual(\'null\', JSON.serialize(null))');
    }
}
