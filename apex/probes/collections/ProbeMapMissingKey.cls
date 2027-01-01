@IsTest
private class ProbeMapMissingKey {
    @IsTest
    static void check() {
        Map<String, Integer> m = new Map<String, Integer>();
        Assert.isNull(m.get('zz'), 'isNull(m.get(\'zz\'))');
    }
}
