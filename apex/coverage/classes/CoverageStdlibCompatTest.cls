@IsTest
private class CoverageStdlibCompatTest {
    enum Shade { LIGHT, MID, DARK }

    class Ranked implements System.Comparable {
        public Integer rank;
        public String tag;
        public Ranked(Integer r, String t) { rank = r; tag = t; }
        public Integer compareTo(Object other) { return rank - ((Ranked) other).rank; }
    }

    class Descending implements Comparator<Ranked> {
        public Integer compare(Ranked a, Ranked b) { return b.rank - a.rank; }
    }

    class Pair {
        public String left;
        public Integer right;
        public Pair(String l, Integer r) { left = l; right = r; }
        public Boolean equals(Object o) {
            if (!(o instanceof Pair)) return false;
            Pair p = (Pair) o;
            return left == p.left && right == p.right;
        }
        public Integer hashCode() { return 31 * left.hashCode() + right; }
    }

    @IsTest
    static void arraysBehaveAsLists() {
        String[] slots = new String[2];
        Assert.areEqual(2, slots.size());
        Assert.isNull(slots[0]);
        slots.add('c');
        Assert.areEqual('c', slots.get(2));
        Integer[] nums = new Integer[]{3, 1, 2};
        nums.sort();
        Assert.areEqual(1, nums[0]);
    }

    @IsTest
    static void sortingHonorsComparableAndComparator() {
        List<Ranked> items = new List<Ranked>{ new Ranked(2, 'b'), new Ranked(1, 'a'), new Ranked(2, 'c') };
        items.sort();
        Assert.areEqual('a', items[0].tag);
        Assert.areEqual('b', items[1].tag);
        items.sort(new Descending());
        Assert.areEqual(2, items[0].rank);
        Assert.areEqual('a', items[2].tag);
        List<Date> days = new List<Date>{ Date.newInstance(2024, 2, 1), Date.newInstance(2024, 1, 1) };
        days.sort();
        Assert.areEqual(1, days[0].month());
    }

    @IsTest
    static void deepCloneCopiesRecords() {
        List<Account> rows = new List<Account>{ new Account(Name = 'A', Id = '001000000000001') };
        List<Account> copy = rows.deepClone();
        copy[0].Name = 'B';
        Assert.areEqual('A', rows[0].Name);
        Assert.isNull(copy[0].Id);
        Assert.isNotNull(rows.deepClone(true)[0].Id);
        Map<String, Account> byKey = new Map<String, Account>{ 'k' => rows[0] };
        Map<String, Account> mapCopy = byKey.deepClone();
        mapCopy.get('k').Name = 'C';
        Assert.areEqual('A', rows[0].Name);
    }

    @IsTest
    static void collectionsUseValueEquality() {
        List<Integer> a = new List<Integer>{1, 2};
        List<Integer> b = new List<Integer>{1, 2};
        Assert.isTrue(a == b);
        Assert.areEqual(a, b);
        List<Integer> c = new List<Integer>{2, 1};
        Assert.isTrue(a != c);
        Set<String> s1 = new Set<String>{'x', 'y'};
        Set<String> s2 = new Set<String>{'y', 'x'};
        Assert.isTrue(s1 == s2);
        Map<String, List<Integer>> m1 = new Map<String, List<Integer>>{ 'k' => a };
        Map<String, List<Integer>> m2 = new Map<String, List<Integer>>{ 'k' => b };
        Assert.isTrue(m1 == m2);
        Assert.isTrue(new List<List<Integer>>{ a }.contains(b));
    }

    @IsTest
    static void customKeysUseEqualsAndHashCode() {
        Map<Pair, String> m = new Map<Pair, String>();
        m.put(new Pair('a', 1), 'one');
        Assert.areEqual('one', m.get(new Pair('a', 1)));
        Assert.isFalse(m.containsKey(new Pair('a', 2)));
        Set<Pair> s = new Set<Pair>{ new Pair('a', 1), new Pair('a', 1) };
        Assert.areEqual(1, s.size());
        Assert.isTrue(new Pair('a', 1) == new Pair('a', 1));
    }

    @IsTest
    static void timeZonesApplyOffsets() {
        TimeZone tz = TimeZone.getTimeZone('America/New_York');
        Datetime winter = Datetime.newInstanceGmt(2024, 1, 15, 13, 5, 0);
        Datetime summer = Datetime.newInstanceGmt(2024, 7, 15, 13, 5, 0);
        Assert.areEqual('America/New_York', tz.getID());
        Assert.isTrue(new Set<String>{ '(GMT-05:00) Eastern Standard Time (America/New_York)', '(GMT-04:00) Eastern Daylight Time (America/New_York)' }.contains(tz.getDisplayName()), tz.getDisplayName());
        Assert.areEqual(-18000000, tz.getOffset(winter));
        Assert.areEqual(-14400000, tz.getOffset(summer));
        Assert.areEqual('America/New_York', tz.toString());
        Assert.areEqual('GMT', TimeZone.getTimeZone('Not/AZone').getID());
        Assert.areEqual('09:05 -0400', summer.format('HH:mm Z', 'America/New_York'));
        Assert.areEqual('Mon 15 Jan 2024 1:05 PM', winter.formatGmt('EEE d MMM yyyy h:mm a'));
    }

    @IsTest
    static void jsonHandlesTypedMapsAndUntypedCasts() {
        Map<String, List<Integer>> typed = (Map<String, List<Integer>>) JSON.deserialize('{"k":[4,5]}', Map<String, List<Integer>>.class);
        Assert.areEqual(5, typed.get('k')[1]);
        Set<String> tags = (Set<String>) JSON.deserialize('["a","b"]', Set<String>.class);
        Assert.isTrue(tags.contains('b'));
        Map<String, Object> raw = (Map<String, Object>) JSON.deserializeUntyped('{"a":[true]}');
        List<Object> a = (List<Object>) raw.get('a');
        Assert.areEqual(true, a[0]);
    }

    @IsTest
    static void booleanValueOfNeverThrows() {
        Assert.isTrue(Boolean.valueOf('TRUE'));
        Assert.isFalse(Boolean.valueOf('nope'));
    }

    @IsTest
    static void assertChecksInstanceTypes() {
        Assert.isInstanceOfType(new Account(), SObject.class);
        Assert.isInstanceOfType('x', String.class, 'is a string');
        Assert.isNotInstanceOfType('x', Account.class);
    }

    @IsTest
    static void cryptoAndEncodingRoundTrip() {
        Blob data = Blob.valueOf('payload');
        Blob key = Crypto.generateAesKey(128);
        Blob mac = Crypto.generateMac('HmacSHA256', data, key);
        Assert.isTrue(Crypto.verifyHMac('HmacSHA256', data, key, mac));
        Assert.isFalse(Crypto.verifyHMac('HmacSHA256', Blob.valueOf('other'), key, mac));
        Blob iv = Crypto.generateAesKey(128);
        Blob cipher = Crypto.encrypt('AES128', key, iv, data);
        Assert.areEqual('payload', Crypto.decrypt('AES128', key, iv, cipher).toString());
        Blob sig = Crypto.signWithCertificate('RSA-SHA256', data, 'LocalCert');
        Assert.isTrue(Crypto.verify('RSA-SHA256', data, sig, 'LocalCert'));
        Dom.Document doc = new Dom.Document();
        Dom.XmlNode root = doc.createRootElement('root', null, null);
        root.setAttribute('ID', 'r1');
        Assert.isTrue(Crypto.signXml('RSA-SHA256', root, 'ID', 'LocalCert').contains('SignatureValue'));
        Assert.areEqual(1, root.getChildElements().size());
        Assert.areEqual(EncodingUtil.convertToHex(mac), EncodingUtil.convertToHex(EncodingUtil.base64Decode(EncodingUtil.base64Encode(mac))));
        Assert.areEqual('a+b%26c%7E*', EncodingUtil.urlEncode('a b&c~*', 'UTF-8'));
        Assert.areEqual('a b&c', EncodingUtil.urlDecode('a+b%26c', 'UTF-8'));
    }

    @IsTest
    static void locationAndAddress() {
        Location sf = Location.newInstance(37.7749, -122.4194);
        Location la = System.Location.newInstance(34.0522, -118.2437);
        Double km = Location.getDistance(sf, la, 'km');
        Assert.isTrue(km > 550 && km < 570);
        Double miles = sf.getDistance(la, 'mi');
        Assert.isTrue(miles > 340 && miles < 355);
        Assert.isTrue(sf.getLatitude() > 37);
        Account acct = new Account(Name = 'Geo', BillingCity = 'Paris', BillingCountry = 'France');
        insert acct;
        acct = [SELECT BillingAddress, ShippingAddress FROM Account WHERE Id = :acct.Id];
        Address addr = acct.BillingAddress;
        Assert.areEqual('Paris', addr.getCity());
        Assert.areEqual('France', addr.country);
        Assert.isNull(acct.ShippingAddress);
    }

    @IsTest
    static void enumMethods() {
        Shade s = Shade.valueOf('MID');
        Assert.areEqual(Shade.MID, s);
        Assert.areEqual('MID', s.name());
        Assert.areEqual(1, s.ordinal());
        Assert.areEqual(3, Shade.values().size());
        Assert.isTrue(Shade.LIGHT.compareTo(Shade.DARK) < 0);
        Assert.isTrue(s.equals(Shade.MID));
    }

    @IsTest
    static void stringMethods() {
        Assert.areEqual('abcd...', 'abcdefghij'.abbreviate(7));
        Assert.areEqual('...ijklmno', 'abcdefghijklmno'.abbreviate(10, 10));
        Assert.areEqual('AB', String.fromCharArray('AB'.getChars()));
        Assert.areEqual(2, 'a,b,,'.split(',').size());
        Assert.areEqual(4, 'a,b,,'.split(',', -1).size());
        Assert.areEqual('i am ', String.getCommonPrefix(new List<String>{'i am a', 'i am b'}));
        Assert.isFalse(String.isNotEmpty(''));
        Assert.areEqual('1-2', String.join(new List<Integer>{1, 2}, '-'));
        Assert.areEqual('abcXef', 'abcdef'.overlay('X', 3, 4));
        Assert.areEqual('x,x', 'x'.repeat(',', 2));
        Assert.areEqual('xba', 'aba'.replaceOnce('a', 'x'));
        Assert.areEqual(3, 'ab12!'.splitByCharacterType().size());
        Assert.areEqual('Bar', 'fooBar'.splitByCharacterTypeCamelCase()[1]);
        Assert.areEqual(2, 'abcd'.indexOfAny('zc'));
        Assert.areEqual(1, 'abcd'.indexOfAnyBut('a'));
        Assert.areEqual(3, 'abcabc'.indexOfChar(97, 1));
        Assert.areEqual(3, 'abcabc'.lastIndexOfChar(97));
        Assert.areEqual(2, 'abc'.indexOfDifference('abd'));
        Assert.isTrue('ab c'.isAlphaSpace());
        Assert.isTrue('1 2'.isNumericSpace());
        Assert.isTrue('a1 b'.isAlphanumericSpace());
        Assert.isTrue('ok!'.isAsciiPrintable());
        Assert.areEqual('domain.com', 'www.domain.com'.removeStartIgnoreCase('WWW.'));
        Assert.areEqual('www.', 'www.domain.com'.removeEndIgnoreCase('.COM').removeEnd('domain'));
        Assert.areEqual(-1, 'elephant'.getLevenshteinDistance('hippo', 2));
        Assert.areEqual('Hi Ann', 'Hi ${who}'.template(new Map<String, Object>{ 'who' => 'Ann' }));
    }
}
