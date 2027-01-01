@IsTest
private class ProbeStrReplace {
    @IsTest
    static void check() {
        Assert.areEqual('xbxcx', 'abaca'.replace('a', 'x'), 'areEqual(\'xbxcx\', \'abaca\'.replace(\'a\', \'x\'))');
        Assert.areEqual('a#b#', 'a12b3'.replaceAll('[0-9]+', '#'), 'areEqual(\'a#b#\', \'a12b3\'.replaceAll(\'[0-9]+\', \'#\'))');
        Assert.areEqual('a#b3', 'a12b3'.replaceFirst('[0-9]+', '#'), 'areEqual(\'a#b3\', \'a12b3\'.replaceFirst(\'[0-9]+\', \'#\'))');
    }
}
