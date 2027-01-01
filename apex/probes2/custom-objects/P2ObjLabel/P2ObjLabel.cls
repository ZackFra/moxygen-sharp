@IsTest
private class P2ObjLabel {
    @IsTest
    static void check() {
        Assert.areEqual('Hello Bo', String.format(System.Label.P2Hello, new List<String>{'Bo'}), '\'Hello Bo\' ;; String.format(System.Label.P2Hello, new List<String>{\'Bo\'})');
    }
}
