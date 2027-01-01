@IsTest
private class P2JsonUntypedTypes {
    @IsTest
    static void check() {
        Map<String, Object> m = (Map<String, Object>) JSON.deserializeUntyped('{"i":1,"l":10000000000,"d":1.5,"b":true,"s":"x","n":null,"a":[1],"o":{}}');
        Assert.isTrue(m.get('i') instanceof Integer, 'm.get(\'i\') instanceof Integer');
        Assert.isTrue(m.get('l') instanceof Long, 'm.get(\'l\') instanceof Long');
        Assert.isTrue(m.get('d') instanceof Decimal, 'm.get(\'d\') instanceof Decimal');
        Assert.isTrue(m.get('b') instanceof Boolean, 'm.get(\'b\') instanceof Boolean');
        Assert.isTrue(m.get('s') instanceof String, 'm.get(\'s\') instanceof String');
        Assert.isTrue(m.containsKey('n'), 'm.containsKey(\'n\')');
        Assert.isTrue(m.get('a') instanceof List<Object>, 'm.get(\'a\') instanceof List<Object>');
        Assert.isTrue(m.get('o') instanceof Map<String, Object>, 'm.get(\'o\') instanceof Map<String, Object>');
    }
}
