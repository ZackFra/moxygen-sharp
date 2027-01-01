@IsTest
private class TextUtilTest {
    @IsTest
    static void shoutsText() {
        Assert.areEqual('ACME', TextUtil.shout('Acme'), 'upper');
    }

    @IsTest
    static void whispersText() {
        Assert.areEqual('acme', TextUtil.whisper('Acme'), 'lower');
    }

    @IsTest
    static void trimsBlankToNull() {
        Assert.areEqual(null, TextUtil.trimToNull('   '), 'blank');
        Assert.areEqual('Acme', TextUtil.trimToNull(' Acme '), 'trim');
    }

    @IsTest
    static void findsTokensIgnoringCase() {
        Assert.isTrue(TextUtil.containsIgnoreCase('Northwind', 'WIND'), 'contains');
        Assert.isFalse(TextUtil.containsIgnoreCase('Northwind', 'south'), 'missing');
    }

    @IsTest
    static void splitsBeforeAndAfter() {
        Assert.areEqual('acct', TextUtil.before('acct:42', ':'), 'before');
        Assert.areEqual('42', TextUtil.after('acct:42', ':'), 'after');
    }

    @IsTest
    static void splitsAndJoinsCsv() {
        List<String> parts = TextUtil.splitCsv('a,b,c');
        Assert.areEqual(3, parts.size(), 'parts');
        Assert.areEqual('a|b|c', TextUtil.join(parts, '|'), 'join');
    }

    @IsTest
    static void replacesTokens() {
        Assert.areEqual('hello world', TextUtil.replaceToken('hello there', 'there', 'world'), 'replace');
    }

    @IsTest
    static void takesLeftAndRight() {
        Assert.areEqual('Nor', TextUtil.left('North', 3), 'left');
        Assert.areEqual('rth', TextUtil.right('North', 3), 'right');
    }

    @IsTest
    static void takesSubstringRange() {
        Assert.areEqual('ort', TextUtil.take('North', 1, 4), 'substring');
    }

    @IsTest
    static void substringPastEndThrows() {
        Boolean thrown = false;
        try {
            TextUtil.take('ab', 0, 5);
        } catch (Exception e) {
            thrown = true;
        }
        Assert.isTrue(thrown, 'substring past the end throws');
    }

    @IsTest
    static void keepsNullShoutsNull() {
        Assert.areEqual(null, TextUtil.shout(null), 'null shout');
        Assert.areEqual('acme', TextUtil.whisper('Acme'), 'whisper lowercases');
        Assert.areNotEqual('nope', TextUtil.whisper('Acme'), 'whisper differs');
    }

    @IsTest
    static void blankChecks() {
        Assert.isTrue(String.isBlank(''), 'empty');
        Assert.isTrue(String.isNotBlank('x'), 'not blank');
    }
}
