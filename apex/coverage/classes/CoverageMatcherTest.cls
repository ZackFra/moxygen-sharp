@IsTest
private class CoverageMatcherTest {
    @IsTest
    static void matchesRequiresTheEntireInput() {
        Assert.isTrue(Pattern.matches('a+', 'aaa'), 'repeated letters match the whole input');
        Assert.isFalse(Pattern.matches('a+', 'aaab'), 'a trailing character fails an entire-input match');
        Assert.isFalse(Pattern.compile('ell').matcher('Hello').matches(), 'a substring is not an entire-input match');
        Assert.isTrue(Pattern.compile('Hello').matcher('Hello').matches(), 'the whole input matches');
    }

    @IsTest
    static void findWalksEachMatch() {
        Matcher matcher = Pattern.compile('a+').matcher('a-aa-b');
        Assert.isTrue(matcher.find(), 'first match');
        Assert.areEqual('a', matcher.group(), 'first group');
        Assert.areEqual(0, matcher.start(), 'first start');
        Assert.areEqual(1, matcher.end(), 'first end');
        Assert.isTrue(matcher.find(), 'second match');
        Assert.areEqual('aa', matcher.group(), 'second group');
        Assert.areEqual(2, matcher.start(), 'second start');
        Assert.areEqual(4, matcher.end(), 'second end');
        Assert.isFalse(matcher.find(), 'no third match');
    }

    @IsTest
    static void capturingGroupsAndLookingAt() {
        Matcher matcher = Pattern.compile('(ab)(c)?').matcher('abX');
        Assert.isTrue(matcher.lookingAt(), 'prefix matches from the start');
        Assert.areEqual('ab', matcher.group(), 'whole prefix');
        Assert.areEqual('ab', matcher.group(1), 'first capturing group');
        Assert.areEqual(null, matcher.group(2), 'optional group that did not match is null');
        Assert.areEqual(2, matcher.groupCount(), 'two capturing groups');
        Assert.isFalse(matcher.matches(), 'prefix is not the entire input');
    }

    @IsTest
    static void replaceAndSplitUseThePattern() {
        Matcher matcher = Pattern.compile('dog').matcher('zzzdogzzzdogzzz');
        Assert.areEqual('zzzcatzzzdogzzz', matcher.replaceFirst('cat'), 'replaceFirst changes the first match');
        matcher = Pattern.compile('a*b').matcher('aabxyzaabxyzabxyzb');
        Assert.areEqual('-xyz-xyz-xyz-', matcher.replaceAll('-'), 'replaceAll changes every match');
        Assert.areEqual('\\$1', Matcher.quoteReplacement('$1'), 'quoteReplacement escapes a group reference');
        List<String> parts = Pattern.compile(':').split('boo:and:moo', 2);
        Assert.areEqual(2, parts.size(), 'positive limit caps the split');
        Assert.areEqual('boo', parts[0], 'first split piece');
        Assert.areEqual('and:moo', parts[1], 'remainder stays together');
        Assert.areEqual('\\QPrice$\\E', Pattern.quote('Price$'), 'quote escapes a regex metacharacter');
        Assert.isTrue(Pattern.matches(Pattern.quote('Price$') , 'Price$'), 'quoted text matches literally');
    }

    @IsTest
    static void regionLimitsTheSearch() {
        Matcher matcher = Pattern.compile('a+').matcher('baab');
        matcher.region(1, 3);
        Assert.areEqual(1, matcher.regionStart(), 'region start');
        Assert.areEqual(3, matcher.regionEnd(), 'region end');
        Assert.isTrue(matcher.matches(), 'region text matches the pattern');
        Assert.areEqual('aa', matcher.group(), 'region match');
        matcher.reset();
        Assert.isTrue(matcher.find(), 'find searches the restored input');
        Assert.areEqual(1, matcher.start(), 'find skips the leading character');
    }
}
