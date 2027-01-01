@IsTest
private class ProbeJsonSerializeList {
    @IsTest
    static void check() {
        Assert.areEqual('[1,2,3]', JSON.serialize(new List<Integer>{1, 2, 3}), 'areEqual(\'[1,2,3]\', JSON.serialize(new List<Integer>{1, 2, 3}))');
    }
}
