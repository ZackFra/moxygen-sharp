@IsTest
private class ProbeStrJoin {
    @IsTest
    static void check() {
        Assert.areEqual('a-b-c', String.join(new List<String>{'a', 'b', 'c'}, '-'), 'areEqual(\'a-b-c\', String.join(new List<String>{\'a\', \'b\', \'c\'}, \'-\'))');
    }
}
