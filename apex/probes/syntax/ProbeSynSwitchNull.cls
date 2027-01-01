@IsTest
private class ProbeSynSwitchNull {
    @IsTest
    static void check() {
        String s = null;
        String r;
        switch on s {
            when null { r = 'null'; }
            when else { r = 'other'; }
        }
        Assert.areEqual('null', r, 'areEqual(\'null\', r)');
    }
}
