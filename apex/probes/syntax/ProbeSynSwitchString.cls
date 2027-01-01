@IsTest
private class ProbeSynSwitchString {
    @IsTest
    static void check() {
        String s = 'zzz';
        String r;
        switch on s {
            when 'a' { r = 'A'; }
            when else { r = 'other'; }
        }
        Assert.areEqual('other', r, 'areEqual(\'other\', r)');
    }
}
