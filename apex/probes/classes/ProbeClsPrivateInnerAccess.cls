@IsTest
private class ProbeClsPrivateInnerAccess {
    @IsTest
    static void check() {
        Assert.areEqual(3, new Box().size, 'areEqual(3, new Box().size)');
    }

    class Box { Integer size = 3; }
}
