@IsTest
private class ProbeStrEscapeSingleQuotes {
    @IsTest
    static void check() {
        Assert.areEqual(8, String.escapeSingleQuotes('O\'Brien').length(), 'areEqual(8, String.escapeSingleQuotes(\'O\\\'Brien\').length())');
    }
}
