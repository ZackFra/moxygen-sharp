@IsTest
private class P2StrFormat {
    @IsTest
    static void check() {
        Assert.areEqual('it\'s x', String.format('it\'\'s {0}', new List<Object>{'x'}), '\'it\\\'s x\' ;; String.format(\'it\\\'\\\'s {0}\', new List<Object>{\'x\'})');
        Assert.areEqual('b a b', String.format('{1} {0} {1}', new List<Object>{'a', 'b'}), '\'b a b\' ;; String.format(\'{1} {0} {1}\', new List<Object>{\'a\', \'b\'})');
    }
}
