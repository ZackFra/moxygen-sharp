@IsTest
private class ProbeLibId {
    @IsTest
    static void check() {
        Id i = Id.valueOf('001000000000001');
        Assert.areEqual(18, String.valueOf(i).length(), 'areEqual(18, String.valueOf(i).length())');
    }
}
