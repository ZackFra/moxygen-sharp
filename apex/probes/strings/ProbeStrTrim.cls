@IsTest
private class ProbeStrTrim {
    @IsTest
    static void check() {
        Assert.areEqual('a b', '  a b  '.trim());
        Assert.areEqual('a b', '  a    b '.normalizeSpace());
    }
}
