@IsTest
private class ProbeSynSwitchInt {
    @IsTest
    static void check() {
        Integer i = 2;
        String r;
        switch on i {
            when 1 { r = 'one'; }
            when 2, 3 { r = 'few'; }
            when else { r = 'many'; }
        }
        Assert.areEqual('few', r, 'areEqual(\'few\', r)');
    }
}
