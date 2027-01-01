@IsTest
private class ProbeStrPad {
    @IsTest
    static void check() {
        Assert.areEqual('007', '7'.leftPad(3, '0'), 'areEqual(\'007\', \'7\'.leftPad(3, \'0\'))');
        Assert.areEqual('ab**', 'ab'.rightPad(4, '*'), 'areEqual(\'ab**\', \'ab\'.rightPad(4, \'*\'))');
    }
}
