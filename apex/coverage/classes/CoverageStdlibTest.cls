@IsTest
private class CoverageStdlibTest {
    @IsTest
    static void stringHelpersMatchDocumentedResults() {
        Assert.areEqual(72, 'Hello'.charAt(0), 'charAt');
        Assert.areEqual(7, 'Hello World'.lastIndexOf('o'), 'lastIndexOf');
        Assert.areEqual('bonana', 'banana'.replaceFirst('a', 'o'), 'replaceFirst');
        Assert.isTrue(''.isEmpty(), 'empty string');
        Assert.isTrue('x'.isNotEmpty(), 'not empty');
        Assert.isTrue('x'.isNotBlank(), 'not blank');
        Assert.areEqual(0, 'Acme'.compareToIgnoreCase('acme'), 'compare ignore case');
        Assert.areEqual('  ab  ', 'ab'.center(6), 'center');
        Assert.areEqual('ell', 'Hello'.mid(1, 3), 'mid');
        Assert.isTrue('Hello'.containsAny('xyzH'), 'containsAny');
        Assert.isTrue('Hello'.containsNone('xyz'), 'containsNone');
        Assert.isTrue('Hello'.containsOnly('Helo'), 'containsOnly');
        Assert.isTrue('Hello World'.containsWhitespace(), 'whitespace');
        Assert.areEqual(6, 'Hello World'.indexOfIgnoreCase('WORLD'), 'index ignore case');
        Assert.areEqual(7, 'Hello World'.lastIndexOfIgnoreCase('O'), 'last index ignore case');
        Assert.areEqual(96354, 'abc'.hashCode(), 'java string hash');
        Assert.areEqual(3, 'abc'.getChars().size(), 'getChars');
        Assert.areEqual(1, 'abc'.getLevenshteinDistance('adc'), 'levenshtein');
        Assert.areEqual(2, 'a,b,c'.split(',', 2).size(), 'split remainder count');
        Assert.areEqual('a', 'a,b,c'.split(',', 2)[0], 'split first');
        Assert.areEqual('b,c', 'a,b,c'.split(',', 2)[1], 'split remainder');
    }

    @IsTest
    static void collectionEqualityAndSetAlgebra() {
        List<String> left = new List<String>{ 'a', 'b' };
        List<String> right = new List<String>{ 'a', 'b' };
        Assert.isTrue(left.equals(right), 'list equals');
        Assert.areEqual(left.hashCode(), right.hashCode(), 'list hash');
        Set<String> seen = new Set<String>{ 'a', 'b', 'c' };
        seen.removeAll(new Set<String>{ 'c' });
        Assert.isFalse(seen.contains('c'), 'removeAll');
        seen.retainAll(new List<String>{ 'a' });
        Assert.areEqual(1, seen.size(), 'retainAll');
        Assert.isTrue(seen.equals(new Set<String>{ 'a' }), 'set equals');
        Map<String, Integer> counts = new Map<String, Integer>();
        counts.put('a', 1);
        Map<String, Integer> copy = counts.clone();
        Assert.isTrue(counts.equals(copy), 'map equals');
        Assert.areEqual(counts.hashCode(), copy.hashCode(), 'map hash');
        List<Account> rows = new List<Account>{ new Account(Name = 'Stdlib') };
        Assert.areEqual('Account', rows.getSObjectType().getDescribe().getName(), 'list sobject type');
    }

    @IsTest
    static void dateTimeAndUserContext() {
        Assert.areEqual(Date.newInstance(2024, 1, 15), Date.parse('1/15/2024'), 'date parse');
        Assert.areEqual(29, Date.daysInMonth(2024, 2), 'leap month');
        Assert.isTrue(Date.isLeapYear(2024), 'leap year');
        Assert.isTrue(Date.newInstance(2024, 1, 1).compareTo(Date.newInstance(2024, 1, 2)) < 0, 'date compare');
        Assert.areEqual(1, Time.newInstance(23, 0, 0, 0).addHours(2).hour(), 'time wrap');
        Datetime stamp = Datetime.parse('1/15/2024, 8:30 AM');
        Assert.areEqual(15, stamp.day(), 'datetime parse');
        Assert.areEqual(8, stamp.hour(), 'datetime hour');
        Assert.areEqual(15, Datetime.parseGmt('2024-01-15 08:30:00').day(), 'datetime parse gmt');
        Assert.isTrue(stamp.compareTo(stamp.addDays(1)) < 0, 'datetime compare');
        Assert.areEqual('Standard', UserInfo.getUserType(), 'user type');
        Id roleId = UserInfo.getUserRoleId();
        UserRole role = [SELECT Id FROM UserRole WHERE Id = :roleId LIMIT 1];
        Assert.areEqual(roleId, role.Id, 'role');
        Boolean unlicensed = false;
        try { UserInfo.isCurrentUserLicensed('ignored'); } catch (TypeException e) { unlicensed = true; }
        Assert.isTrue(unlicensed, 'unknown namespace');
        Assert.areEqual('Theme4d', UserInfo.getUiThemeDisplayed(), 'ui theme');
        Assert.isFalse(System.isBatch(), 'not batch');
        Assert.isFalse(System.isFuture(), 'not future');
        Assert.isFalse(System.isQueueable(), 'not queueable');
        Assert.isFalse(System.isScheduled(), 'not scheduled');
        Assert.isFalse(System.equals('a', 'A'), 'system equals is case sensitive');
        Assert.isTrue(System.equals('a', 'a'), 'system equals same string');
        Assert.areEqual('/apex/local', System.currentPageReference().getUrl(), 'page reference');
    }

    @IsTest
    static void decimalMathAndEncoding() {
        Decimal amount = 12.3400;
        Assert.areEqual(12.34, amount.stripTrailingZeros(), 'strip zeros');
        Assert.areEqual(12, amount.abs().intValue(), 'abs');
        Assert.areEqual(16, Decimal.valueOf(4).pow(2).intValue(), 'pow');
        Assert.areEqual(3, Math.sqrt(9), 'sqrt');
        Assert.areEqual(8, Math.pow(2, 3), 'math pow');
        Assert.areEqual(-1, Math.signum(-4), 'signum');
        Assert.areEqual(0, Math.sin(0), 'sin');
        Assert.areEqual(1, Math.cos(0), 'cos');
        Assert.areEqual(2, Math.floor(2.9), 'floor decimal');
        Assert.areEqual('12', 12.intValue().format(), 'int format');
        Double ratio = Double.valueOf('3.6');
        Assert.areEqual(4, ratio.round(), 'double round');
        Assert.areEqual('hi', EncodingUtil.convertFromHex(EncodingUtil.convertToHex(Blob.valueOf('hi'))).toString(), 'hex round trip');
        Assert.areEqual('a b', EncodingUtil.urlDecode(EncodingUtil.urlEncode('a b', 'UTF-8'), 'UTF-8'), 'url decode');
    }
}
