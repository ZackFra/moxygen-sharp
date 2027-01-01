@IsTest
private class ProbeClsInstanceInit {
    @IsTest
    static void check() {
        Assert.areEqual(5, new Thing().v);
    }

    class Thing { Integer v; { v = 5; } }
}
