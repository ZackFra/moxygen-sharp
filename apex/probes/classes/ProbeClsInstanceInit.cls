@IsTest
private class ProbeClsInstanceInit {
    @IsTest
    static void check() {
        Assert.areEqual(5, new Thing().v, 'areEqual(5, new Thing().v)');
    }

    class Thing { public Integer v; { v = 5; } }
}
