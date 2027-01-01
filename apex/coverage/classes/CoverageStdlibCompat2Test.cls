@IsTest
private class CoverageStdlibCompat2Test {
    class Dto { Integer amount; String label; transient Integer hidden; }
    class Sparse { Integer missingCount; String missingText; }

    static String hex(Blob b) { return EncodingUtil.convertToHex(b); }
    static String digest(String alg, String input) { return hex(Crypto.generateDigest(alg, Blob.valueOf(input))); }

    @IsTest
    static void cryptoAlgorithms() {
        Assert.areEqual('e642824c3f8cf24ad09234ee7d3c766fc9a3a5168d0c94ad73b46fdf', digest('SHA3-224', 'abc'), 'sha3-224');
        Assert.areEqual('3a985da74fe225b2045c172d6bd390bd855f086e3e9d525b46bfe24511431532', digest('SHA3-256', 'abc'), 'sha3-256');
        Assert.areEqual('ec01498288516fc926459f58e2c6ad8df9b473cb0fc08c2596da7cf0e49be4b298d88cea927ac7f539f1edf228376d25', digest('SHA3-384', 'abc'), 'sha3-384');
        Assert.areEqual('b751850b1a57168a5693cd924b6b096e08f621827444f70d884f5d0240d2712e10e116e9192af3c91a7ec57647e3934057340b4cf408d5a56592f8274eec53f0', digest('SHA3-512', 'abc'), 'sha3-512');
        Assert.areEqual('8a5720b2ca0cae7b89ad399c5daab22c29f5c72bcf30ab81e807d9bda95b4580', digest('SHA3-256', 'a'.repeat(300)), 'multi-block sha3');
        Assert.areEqual('48da203588bac88ca21d843f0dd201e15e33fe08a4db11ff4f07d2b62e2e10dee4e55d49612a658a9e5ac2c0a6b8e945', hex(Crypto.generateMac('hmacSHA384', Blob.valueOf('d'), Blob.valueOf('k'))), 'hmac sha384');
        String failure;
        try { Crypto.generateAesKey(100); } catch (InvalidParameterValueException caughtEx) { failure = caughtEx.getMessage(); }
        Assert.areEqual('Invalid size for AES key generation (must be 128, 192, or 256)', failure, 'bad key size');
    }

    @IsTest
    static void dateParsingAndArithmetic() {
        Date d = Date.newInstance(2024, 3, 1);
        Long offset = 10;
        Assert.areEqual(Date.newInstance(2024, 3, 11), d + offset, 'long offset');
        Assert.areEqual(10, d.daysBetween(d + 10), 'days between');
        Integer failures = 0;
        try { Date.valueOf('not a date'); } catch (TypeException caughtEx) { failures++; }
        try { Date.valueOf('nope'); } catch (TypeException caughtEx) { failures++; }
        try { Datetime.valueOf('nope'); } catch (TypeException caughtEx) { failures++; }
        Assert.areEqual(3, failures, 'invalid dates');
    }

    @IsTest
    static void stringOrdering() {
        String low = 'abc';
        String high = 'abd';
        String none;
        Assert.isTrue('abc' < 'abd', 'literals');
        Assert.isTrue(low < high && high >= low, 'variables');
        Assert.isTrue('a' < 'B', 'case-insensitive');
        Assert.isTrue('a' <= 'A', 'equal ignoring case');
        Assert.isTrue(none < low, 'null first');
        Assert.isTrue(low.toUpperCase() > 'AAA', 'call operand');
    }

    @IsTest
    static void stringFormatAndPadding() {
        List<Object> args = new List<Object>{'x', true, null};
        Assert.areEqual('it\'s x', String.format('it\'\'s {0}', args), 'doubled quote');
        Assert.areEqual('it\'s x', String.format('it\'s {0}', args), 'lone quote');
        Assert.areEqual('{0} x', String.format('\'{0}\' {0}', args), 'quoted placeholder');
        Assert.areEqual('true null {7}', String.format('{1} {2} {7}', args), 'values');
        Assert.areEqual('{1}', String.format('{0}', new List<String>{'{1}', 'y'}), 'single pass');
        Assert.areEqual('abxyx', 'ab'.rightPad(5, 'xy'), 'right pad');
        Assert.areEqual('xyxab', 'ab'.leftPad(5, 'xy'), 'left pad');
    }

    @IsTest
    static void jsonShapes() {
        Sparse s = (Sparse) JSON.deserialize('{}', Sparse.class);
        Assert.isNull(s.missingCount, 'missing integer');
        Map<String, List<Map<String, Integer>>> m = (Map<String, List<Map<String, Integer>>>) JSON.deserialize('{"k":[{"x":1}]}', Map<String, List<Map<String, Integer>>>.class);
        Assert.areEqual(1, m.get('k')[0].get('x'), 'nested generic type');
        JSONParser p = JSON.createParser('[1]');
        p.nextToken();
        Assert.areEqual('START_ARRAY', p.getCurrentToken().name(), 'token name');
        Map<String, Object> raw = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(new Account(Name = 'a')));
        Assert.areEqual('Account', ((Map<String, Object>) raw.get('attributes')).get('type'), 'attributes');
        SObject o = (SObject) JSON.deserialize('{"attributes":{"type":"Account"},"Name":"g"}', SObject.class);
        Assert.isTrue(o instanceof Account, 'generic sobject');
        Dto d = new Dto();
        d.amount = 1; d.label = 'l'; d.hidden = 2;
        Assert.isFalse(JSON.serialize(d).contains('hidden'), 'transient skipped');
        Integer failures = 0;
        try { JSON.deserialize('{"a":1}', List<Integer>.class); } catch (JSONException caughtEx) { failures++; }
        try { JSON.deserialize('"x"', Set<Integer>.class); } catch (JSONException caughtEx) { failures++; }
        try { JSON.deserialize('[1]', Map<String, Integer>.class); } catch (JSONException caughtEx) { failures++; }
        try { JSON.deserialize('{"Name":"g"}', SObject.class); } catch (JSONException caughtEx) { failures++; }
        Assert.areEqual(4, failures, 'shape mismatches');
    }

    @IsTest
    static void blobsAndUuids() {
        String failure;
        try { EncodingUtil.convertFromHex('c328').toString(); } catch (StringException caughtEx) { failure = caughtEx.getMessage(); }
        Assert.areEqual('BLOB is not a valid UTF-8 string', failure, 'invalid utf8');
        String pdf = Blob.toPdf('<p>Hello (world)</p>').toString();
        Assert.isTrue(pdf.startsWith('%PDF-'), 'pdf header');
        Assert.isTrue(pdf.contains('Hello \\(world\\)'), 'pdf text');
        UUID u = UUID.fromString('F47AC10B-58CC-4372-A567-0E02B2C3D479');
        Assert.areEqual('f47ac10b-58cc-4372-a567-0e02b2c3d479', u.toString(), 'canonical');
        Assert.isTrue(u.equals(UUID.fromString(u.toString())), 'equals');
        Assert.areEqual(-1156425726, u.hashCode(), 'hash');
        Assert.areEqual('00000001-0002-0003-0004-000000000005', UUID.fromString('1-2-3-4-5').toString(), 'short groups');
        Boolean bad = false;
        try { UUID.fromString('nope'); } catch (IllegalArgumentException caughtEx) { bad = true; }
        Assert.isTrue(bad, 'bad uuid');
    }

    @IsTest
    static void urlComponents() {
        Url u = new Url('https://user@example.com:8443/a/b?x=1#frag');
        Assert.areEqual('user', u.getUserInfo(), 'user');
        Assert.areEqual('user@example.com:8443', u.getAuthority(), 'authority');
        Assert.areEqual(8443, u.getPort(), 'port');
        Assert.areEqual('/a/b?x=1', u.getFile(), 'file');
        Assert.areEqual('x=1', u.getQuery(), 'query');
        Assert.areEqual('frag', u.getRef(), 'ref');
        Url bare = new Url('https://example.com');
        Assert.areEqual(-1, bare.getPort(), 'no port');
        Assert.areEqual(443, bare.getDefaultPort(), 'default port');
        Assert.areEqual('', bare.getPath(), 'empty path');
        Assert.isNull(bare.getQuery(), 'no query');
        Assert.areEqual('https://e.com/a/d?q=1#r', new Url(new Url('https://e.com/a/b/c'), '../d?q=1#r').toExternalForm(), 'relative');
        Assert.isFalse(new Url('https://e.com/a').sameFile(new Url('https://e.com/b')), 'different file');
        Boolean bad = false;
        try { new Url('not a url'); } catch (StringException caughtEx) { bad = true; }
        Assert.isTrue(bad, 'bad url');
    }

    @IsTest
    static void cacheWithoutDefaultPartition() {
        Integer failures = 0;
        try { Cache.Org.put('k1', 'v'); } catch (Cache.Org.OrgCacheException caughtEx) { failures++; }
        try { Cache.Org.get('k1'); } catch (Cache.Org.OrgCacheException caughtEx) { failures++; }
        try { Cache.Session.put('k1', 5, 300); } catch (Cache.Session.SessionCacheException caughtEx) { failures++; }
        try { Cache.Org.put('local.Unknown.k1', 'v'); } catch (Cache.Org.OrgCacheException caughtEx) { failures++; }
        Assert.areEqual(4, failures, 'missing partitions');
        Cache.OrgPartition part = Cache.Org.getPartition('local.Compat2');
        Cache.Org.put('local.Compat2.k1', 'v');
        Assert.areEqual('v', part.get('k1'), 'qualified key');
        part.remove('k1');
        Assert.areEqual(Cache.Visibility.ALL, Cache.Visibility.values()[0], 'visibility order');
    }

    @IsTest
    static void zipArchives() {
        Compression.ZipWriter w = new Compression.ZipWriter();
        Assert.areEqual(Compression.Level.BEST_SPEED, w.getLevel(), 'default level');
        w.setLevel(Compression.Level.BEST_COMPRESSION);
        w.addEntry('a.txt', Blob.valueOf('abc'.repeat(100)));
        w.addEntry('dir/b.txt', Blob.valueOf('world!'));
        Compression.ZipReader r = new Compression.ZipReader(w.getArchive());
        Assert.areEqual(2, r.getEntries().size(), 'entries');
        Assert.areEqual(300, r.extract('a.txt').size(), 'round trip');
        Assert.isTrue(r.getEntry('a.txt').getCompressedSize() < 300, 'compressed');
        Compression.ZipEntry e = r.getEntriesMap().get('dir/b.txt');
        Assert.areEqual(6, e.getUncompressedSize(), 'size');
        Assert.areEqual('world!', r.extract(e).toString(), 'extract entry');
        Assert.areEqual('a.txt,dir/b.txt', String.join(r.getEntryNames(), ','), 'names');
        Assert.isNull(r.getEntry('zzz'), 'missing entry');
        Integer failures = 0;
        try { w.addEntry('a.txt', Blob.valueOf('x')); } catch (Compression.ZipException caughtEx) { failures++; }
        try { new Compression.ZipReader(Blob.valueOf('nope')); } catch (Compression.ZipException caughtEx) { failures++; }
        Assert.areEqual(2, failures, 'zip errors');
        w.removeEntry('a.txt');
        w.setMethod(Compression.Method.STORED);
        Assert.areEqual(Compression.Method.STORED, new Compression.ZipReader(w.getArchive()).getEntry('dir/b.txt').getMethod(), 'stored');
    }

    static Object eval(FormulaEval.FormulaReturnType kind, String text, Account a) {
        return Formula.builder().withType(Account.SObjectType).withReturnType(kind).withFormula(text).build().evaluate(a);
    }

    @IsTest
    static void formulaEvaluation() {
        Account a = new Account(Name = 'abc', NumberOfEmployees = 4);
        FormulaEval.FormulaInstance f = Formula.builder().withType(Account.SObjectType).withReturnType(FormulaEval.FormulaReturnType.INTEGER).withFormula('NumberOfEmployees * 2').build();
        Assert.areEqual(8, f.evaluate(a), 'integer');
        Assert.isTrue(f.getReferencedFields().contains('NumberOfEmployees'), 'fields');
        Assert.areEqual(1, eval(FormulaEval.FormulaReturnType.INTEGER, 'NumberOfEmployees / 2.4', a), 'truncates');
        Assert.areEqual(0.5, eval(FormulaEval.FormulaReturnType.DECIMAL, 'NumberOfEmployees / 8', a), 'decimal');
        Assert.areEqual('ABCx', eval(FormulaEval.FormulaReturnType.STRING, 'UPPER(Name) & \'x\'', a), 'string');
        Assert.areEqual(true, eval(FormulaEval.FormulaReturnType.BOOLEAN, 'NumberOfEmployees > 3', a), 'boolean');
        Assert.areEqual(Date.newInstance(2024, 1, 2), eval(FormulaEval.FormulaReturnType.DATE, 'DATE(2024,1,2)', a), 'date');
        Assert.isNull(eval(FormulaEval.FormulaReturnType.INTEGER, 'AnnualRevenue + 1', a), 'blank');
        Assert.areEqual(1, Formula.builder().withType(Account.SObjectType).withReturnType(FormulaEval.FormulaReturnType.INTEGER).withFormula('AnnualRevenue + 1').treatNumericNullAsZero(true).build().evaluate(a), 'blank as zero');
        Assert.areEqual('Hi abc', Formula.builder().withType(Account.SObjectType).withReturnType(FormulaEval.FormulaReturnType.STRING).withFormula('Hi {!Name}').parseAsTemplate(true).build().evaluate(a), 'template');
        Boolean bad = false;
        try { eval(FormulaEval.FormulaReturnType.INTEGER, 'Nope + 1', a); } catch (FormulaValidationException caughtEx) { bad = true; }
        Assert.isTrue(bad, 'unknown field');
    }

    @IsTest
    static void xmlStreamText() {
        XmlStreamReader x = new XmlStreamReader('<r><c>t</c></r>');
        x.nextTag();
        x.nextTag();
        x.next();
        Assert.areEqual('t', x.getText(), 'text');
    }
}
