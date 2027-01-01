@IsTest
private class P2StrJoinMixed {
    @IsTest
    static void check() {
        Assert.areEqual('1,2', String.join(new List<Integer>{1, 2}, ','), '\'1,2\' ;; String.join(new List<Integer>{1, 2}, \',\')');
        Assert.areEqual('a', String.join(new Set<String>{'a'}, ','), '\'a\' ;; String.join(new Set<String>{\'a\'}, \',\')');
    }
}
