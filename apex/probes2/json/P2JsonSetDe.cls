@IsTest
private class P2JsonSetDe {
    @IsTest
    static void check() {
        Set<String> s = (Set<String>) JSON.deserialize('["a","a","b"]', Set<String>.class);
        Assert.areEqual(2, s.size(), '2 ;; s.size()');
    }
}
