@IsTest
private class ProbeLibBlobSize {
    @IsTest
    static void check() {
        Assert.areEqual(5, Blob.valueOf('hello').size(), 'areEqual(5, Blob.valueOf(\'hello\').size())');
    }
}
