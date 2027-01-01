@IsTest
private class P2JsonNestedColl {
    @IsTest
    static void check() {
        Map<String, List<Map<String, Integer>>> m = (Map<String, List<Map<String, Integer>>>) JSON.deserialize('{"k":[{"x":1}]}', Map<String, List<Map<String, Integer>>>.class);
        Assert.areEqual(1, m.get('k')[0].get('x'), '1 ;; m.get(\'k\')[0].get(\'x\')');
    }
}
