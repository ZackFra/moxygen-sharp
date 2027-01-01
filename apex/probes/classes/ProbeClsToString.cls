@IsTest
private class ProbeClsToString {
    @IsTest
    static void check() {
        Assert.areEqual('custom', new Thing().toString(), 'areEqual(\'custom\', new Thing().toString())');
    }

    class Thing { public override String toString() { return 'custom'; } }
}
