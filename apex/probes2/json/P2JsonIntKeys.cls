@IsTest
private class P2JsonIntKeys {
    @IsTest
    static void check() {
        Map<Integer, String> m = new Map<Integer, String>{1 => 'a'};
        Assert.areEqual('{"1":"a"}', JSON.serialize(m), '\'{"1":"a"}\' ;; JSON.serialize(m)');
        Assert.areEqual('a', ((Map<Integer, String>) JSON.deserialize('{"1":"a"}', Map<Integer, String>.class)).get(1), '\'a\' ;; ((Map<Integer, String>) JSON.deserialize(\'{"1":"a"}\', Map<Integer, String>.class)).get(1)');
    }
}
