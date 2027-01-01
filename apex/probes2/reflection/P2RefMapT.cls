@IsTest
private class P2RefMapT {
    @IsTest
    static void check() {
        Map<String, Integer> m = (Map<String, Integer>) Type.forName('Map<String,Integer>').newInstance();
        Assert.areEqual(0, m.size(), '0 ;; m.size()');
    }
}
