@IsTest
private class ProbeSynNullCoalesce {
    @IsTest
    static void check() {
        String s = null;
        Assert.areEqual('dflt', s ?? 'dflt', 'areEqual(\'dflt\', s ?? \'dflt\')');
    }
}
