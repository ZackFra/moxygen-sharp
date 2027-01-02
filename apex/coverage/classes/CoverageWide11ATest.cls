@IsTest
private class CoverageWide11ATest {
    static String log = '';
    static Integer trace(String s) { log += s + ' '; return log.length(); }

    static Integer first = trace('a');
    static { trace('s1'); }
    static final Integer second = trace('b');
    static { trace('s2'); }
    static Integer third = trace('c');
    static String staticOrder = log;

    static User makeUser(String profile) {
        User u = new User(LastName = 'W11', Alias = 'w11a', Email = 'w11a@example.com', Username = 'w11a@example.com',
            TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US',
            ProfileId = [SELECT Id FROM Profile WHERE Name = :profile].Id);
        insert u;
        return u;
    }

    static void grant(User u, PermissionSet p) {
        p.Name = 'W11p';
        p.Label = 'W11p';
        insert p;
        insert new PermissionSetAssignment(AssigneeId = u.Id, PermissionSetId = p.Id);
    }

    static String crud(SObjectType t) {
        DescribeSObjectResult d = t.getDescribe();
        return (d.isAccessible() ? 'R' : '-') + (d.isCreateable() ? 'C' : '-') + (d.isUpdateable() ? 'U' : '-') + (d.isDeletable() ? 'D' : '-');
    }

    static String queryError(String soql) {
        try { Database.query(soql); } catch (QueryException e) { return e.getMessage(); }
        return 'ok';
    }

    static String jsonError(String text, Type t) {
        try { JSON.deserialize(text, t); } catch (JSONException e) { return e.getMessage(); }
        return 'ok';
    }

    static String sortError(List<Object> items) {
        try { items.sort(); } catch (ListException e) { return e.getMessage(); }
        return 'ok';
    }

    @IsTest
    static void keySetIsLive() {
        Map<String, String> m = new Map<String, String>{ 'a' => '1', 'b' => '2' };
        Set<String> keys = m.keySet();
        Set<String> other = m.keySet();
        Assert.isFalse(keys === other);
        m.put('c', '3');
        m.put(null, 'n');
        Assert.areEqual(4, keys.size());
        Assert.isTrue(keys.contains(null));
        keys.remove(null);
        keys.remove('a');
        Assert.areEqual(2, m.size());
        Assert.isFalse(other.contains('a'));
        Assert.isTrue(keys.removeAll(new List<String>{ 'b' }));
        m.putAll(new Map<String, String>{ 'd' => '4' });
        Assert.isTrue(keys.retainAll(new Set<String>{ 'c' }));
        Assert.areEqual('{c=3}', String.valueOf(m));
        Set<String> copy = keys.clone();
        copy.add('z');
        Assert.areEqual(1, m.size());
        for (String k : m.keySet()) m.remove(k);
        Assert.areEqual(0, keys.size());
        m.put('e', '5');
        for (String k : keys) { keys.remove(k); break; }
        Assert.areEqual(0, m.size());
        m.put('f', '6');
        keys.addAll(new Set<String>());
        keys.clear();
        Assert.areEqual(0, m.size());
        Map<String, Object> fields = new Account(Name = 'x').getPopulatedFieldsAsMap();
        fields.keySet().remove('Name');
        Assert.areEqual(0, fields.size());
    }

    @IsTest
    static void recordListsAreInstancesOfRecords() {
        Object contacts = new List<Contact>();
        Assert.isTrue(contacts instanceof SObject);
        Assert.isTrue(contacts instanceof Contact);
        Assert.isFalse(contacts instanceof Account);
        Object widened = (List<Object>) new List<Contact>();
        Assert.isTrue(widened instanceof SObject);
        Object rows = [SELECT Id FROM Contact LIMIT 0];
        Assert.isTrue(rows instanceof Contact);
        Object anyRows = new List<SObject>{ new Contact() };
        Assert.isTrue(anyRows instanceof Account);
        Object aggregates = [SELECT COUNT(Id) c FROM Contact];
        Assert.isTrue(aggregates instanceof SObject);
        Assert.isFalse(aggregates instanceof Account);
        Object plain = new List<Object>();
        Assert.isFalse(plain instanceof SObject);
        Object setOf = new Set<Contact>();
        Assert.isFalse(setOf instanceof SObject);
    }

    @IsTest
    static void minimumAccessDescribe() {
        User u = makeUser('Minimum Access - Salesforce');
        Assert.isTrue([SELECT RecordId, HasEditAccess FROM UserRecordAccess WHERE UserId = :u.Id AND RecordId = :u.Id].HasEditAccess);
        System.runAs(u) {
            Assert.areEqual('RCU-', crud(User.SObjectType));
            Assert.areEqual('R--D', crud(Group.SObjectType));
            Assert.areEqual('RC-D', crud(GroupMember.SObjectType));
            Assert.areEqual('----', crud(Profile.SObjectType));
            Assert.areEqual('----', crud(UserRole.SObjectType));
            Assert.areEqual('----', crud(Report.SObjectType));
            Assert.areEqual('R---', crud(Task.SObjectType));
            Assert.areEqual('R---', crud(Topic.SObjectType));
            Assert.areEqual('R-UD', crud(CollaborationGroup.SObjectType));
            Assert.areEqual('R---', crud(Folder.SObjectType));
            Assert.isTrue(User.Title.getDescribe().isUpdateable());
            Assert.isFalse(User.ProfileId.getDescribe().isAccessible());
            Assert.isTrue(queryError('SELECT Id FROM Profile WITH USER_MODE LIMIT 1').startsWith('sObject type \'Profile\' is not supported.'));
            Assert.isTrue(queryError('SELECT Profile.Name FROM User WITH USER_MODE LIMIT 1').startsWith('No such relation \'Profile\' on entity \'User\'.'));
            Database.update(new User(Id = u.Id, Title = 't'), AccessLevel.USER_MODE);
        }
    }

    @IsTest
    static void userPermissionsOpenAccess() {
        User u = makeUser('Minimum Access - Salesforce');
        grant(u, new PermissionSet(PermissionsViewSetup = true, PermissionsViewRoles = true, PermissionsRunReports = true,
            PermissionsEditTask = true, PermissionsActivitiesAccess = true));
        System.runAs(u) {
            Assert.areEqual('R---', crud(Profile.SObjectType));
            Assert.areEqual('R---', crud(UserRole.SObjectType));
            Assert.areEqual('R---', crud(Report.SObjectType));
            Assert.areEqual('RCUD', crud(Task.SObjectType));
            Assert.areEqual('R---', crud(Event.SObjectType));
            DescribeFieldResult d = User.ProfileId.getDescribe();
            Assert.isTrue(d.isAccessible());
            Assert.isFalse(d.isUpdateable());
        }
    }

    @IsTest
    static void standardUserDescribe() {
        User u = makeUser('Standard User');
        System.runAs(u) {
            Assert.areEqual('R---', crud(Profile.SObjectType));
            Assert.areEqual('R---', crud(Report.SObjectType));
            Assert.areEqual('RCU-', crud(Topic.SObjectType));
            Assert.areEqual('RCUD', crud(Task.SObjectType));
        }
    }

    @IsTest
    static void recordAccessQueryRules() {
        String tail = ' FROM UserRecordAccess WHERE UserId = \'' + UserInfo.getUserId() + '\' AND RecordId = \'001000000000001\'';
        String rule = 'Can filter on only UserId = [single ID], either RecordId = [single ID] or RecordId IN [list of IDs], and Has*Access = true';
        Assert.areEqual('Where clause must contain Has*Access = true when selecting only RecordId', queryError('SELECT RecordId' + tail));
        Assert.areEqual('RecordId field must be selected', queryError('SELECT COUNT()' + tail));
        Assert.areEqual('RecordId field must be selected', queryError('SELECT HasReadAccess' + tail));
        Assert.areEqual('Can select only RecordId, a Has*Access field, and MaxAccessLevel', queryError('SELECT RecordId, UserId' + tail));
        Assert.areEqual(rule, queryError('SELECT RecordId' + tail + ' AND HasReadAccess = false'));
        Assert.areEqual(rule, queryError('SELECT RecordId' + tail + ' AND HasReadAccess = true AND HasEditAccess = true'));
        Assert.areEqual(rule, queryError('SELECT RecordId' + tail + ' AND MaxAccessLevel = \'Read\''));
        Assert.areEqual('ok', queryError('SELECT RecordId' + tail + ' AND HasReadAccess = true LIMIT 1'));
        Assert.areEqual('ok', queryError('SELECT RecordId, MaxAccessLevel' + tail + ' ORDER BY RecordId'));
    }

    class Holder { public Object o; public List<Object> items; }
    enum Shade { Z, A, M }

    @IsTest
    static void jsonRejectsObjectTargets() {
        String unsupported = 'Apex Type unsupported in JSON: Object';
        Assert.areEqual(unsupported, jsonError('["a"]', List<Object>.class));
        Assert.areEqual(unsupported, jsonError('[null]', List<Object>.class));
        Assert.areEqual(unsupported, jsonError('["a"]', Set<Object>.class));
        Assert.areEqual(unsupported, jsonError('{"a":null}', Map<String, Object>.class));
        Assert.areEqual(unsupported, jsonError('{"a":[1]}', Map<String, List<Object>>.class));
        Assert.areEqual(unsupported, jsonError('"a"', Object.class));
        Assert.areEqual(unsupported, jsonError('{"o":1}', Holder.class));
        Assert.areEqual(unsupported, jsonError('{"items":[1]}', Holder.class));
        Assert.areEqual('No mapping for apex type: Object', jsonError('{"a":"b"}', Map<Object, String>.class));
        Assert.areEqual('ok', jsonError('[]', List<Object>.class));
        Assert.areEqual('ok', jsonError('{}', Map<String, Object>.class));
        Assert.areEqual('ok', jsonError('{"o":null}', Holder.class));
        Assert.isNull(JSON.deserialize('null', Object.class));
        Assert.areEqual('Malformed JSON: Expected \'{\' at the beginning of object', jsonError('"A"', Shade.class));
        Assert.isNull(JSON.deserialize('{}', Shade.class));
    }

    @IsTest
    static void platformText() {
        String user = 'AccessLevel:[SYSTEM_MODE=AccessLevel:[SYSTEM_MODE=(already output), USER_MODE=(already output), currentAccessPermissions=SYSTEM_MODE, permSetId=null], USER_MODE=(already output), currentAccessPermissions=USER_MODE, permSetId=null]';
        Assert.areEqual(user, String.valueOf(AccessLevel.USER_MODE));
        Assert.areEqual(user, AccessLevel.USER_MODE.toString());
        Assert.areEqual(user, '' + AccessLevel.USER_MODE);
        Object boxed = AccessLevel.USER_MODE;
        Assert.areEqual(user, '' + boxed);
        Assert.areEqual('(' + user + ')', String.valueOf(new List<AccessLevel>{ AccessLevel.USER_MODE }));
        Assert.areEqual(user, String.format('{0}', new List<Object>{ AccessLevel.USER_MODE }));
        Assert.isTrue(String.valueOf(AccessLevel.SYSTEM_MODE).startsWith('AccessLevel:[SYSTEM_MODE=(already output), USER_MODE=AccessLevel:['));
        try {
            JSON.serialize(AccessLevel.USER_MODE);
            Assert.fail();
        } catch (JSONException e) {
            Assert.areEqual('Type unsupported in JSON: common.apex.methods.AccessLevelEnum', e.getMessage());
        }
        try {
            AccessLevel.SYSTEM_MODE.withPermissionSetId('0PS000000000001');
            Assert.fail();
        } catch (SecurityException e) {
            Assert.areEqual('Cannot use permission set elevation on SYSTEM_MODE', e.getMessage());
        }
        Account a = new Account(Name = 'Test');
        insert a;
        Test.setFixedSearchResults(new List<Id>{ a.Id });
        Search.SearchResults rs = Search.find('FIND {Test} RETURNING Account(Name)');
        Search.SearchResult r = rs.get('Account')[0];
        Assert.isTrue(String.valueOf(r).startsWith('SearchResult:[delegate=common.apex.search.SearchResult@'));
        Assert.areEqual(String.valueOf(r), r.toString());
        Assert.isTrue(String.valueOf(rs).startsWith('SearchResults:[delegate=common.apex.search.SearchResults@'));
    }

    abstract class Base {
        String seen;
        Base() { seen = peek(); }
        abstract String peek();
    }
    class Implicit extends Base {
        final Integer v = 1;
        Integer w = 2;
        public override String peek() { w = 3; return '' + v; }
    }
    class Explicit extends Base {
        Integer v = 1;
        Explicit() {}
        public override String peek() { return '' + v; }
    }
    class Ordered {
        Integer a = trace('af');
        { trace('i1'); }
        Integer b = trace('bf');
        Integer c = b + trace('cf');
        { trace('i2'); }
        Ordered() { trace('c'); }
        Ordered(Integer x) { this(); trace('c2'); }
    }

    @IsTest
    static void initializationOrder() {
        Assert.areEqual('a s1 b s2 c ', staticOrder);
        Implicit i = new Implicit();
        Assert.areEqual('null', i.seen);
        Assert.areEqual(2, i.w);
        Assert.areEqual('1', new Explicit().seen);
        log = '';
        new Ordered(1);
        Assert.areEqual('af i1 bf cf i2 c c2 ', log);
    }

    class CodedException extends Exception { public Integer code = 3; }
    class NeedsArg { public NeedsArg(Integer v) {} }
    class NullCompare implements Comparable { public Integer compareTo(Object o) { return null; } }
    class NullComparator implements Comparator<String> { public Integer compare(String a, String b) { return null; } }
    class Same { public Boolean equals(Object o) { return o instanceof Same; } public Integer hashCode() { return 1; } }
    class Hashed { public Integer hashCode() { return 42; } }

    @IsTest
    static void classSemantics() {
        Assert.areEqual('CodedException:[code=3]: m', String.valueOf(new CodedException('m')));
        try {
            NeedsArg.class.newInstance();
            Assert.fail();
        } catch (TypeException e) {
            Assert.areEqual('CoverageWide11ATest.NeedsArg does not have a no-arg constructor', e.getMessage());
        }
        Assert.areEqual(1, new Set<Object>{ new Same(), new Same() }.size());
        Assert.isTrue(new Map<Object, Integer>{ new Same() => 1 }.containsKey(new Same()));
        Assert.areEqual(42, System.hashCode(new Hashed()));
    }

    @IsTest
    static void sorting() {
        String bad = 'One or more of the items in this list is not Comparable.';
        List<NullCompare> one = new List<NullCompare>{ new NullCompare() };
        one.sort();
        one.add(new NullCompare());
        try { one.sort(); Assert.fail(); } catch (ListException e) { Assert.areEqual(bad, e.getMessage()); }
        try { new List<String>{ 'b', 'a' }.sort(new NullComparator()); Assert.fail(); } catch (ListException e) {
            Assert.areEqual('One or more of the items in this list cannot be compared.', e.getMessage());
        }
        try { new List<Shade>{ Shade.M, Shade.A }.sort(); Assert.fail(); } catch (ListException e) { Assert.areEqual(bad, e.getMessage()); }
        Assert.areEqual(bad, sortError(new List<Object>{ Shade.M, Shade.A }));
        Assert.areEqual(bad, sortError(new List<Object>{ new Account(Name = 'x'), 'b', 1 }));
        List<Object> mixed = new List<Object>{ 't', null, 2, true, 's', 1, false };
        mixed.sort();
        Assert.areEqual('(null, false, true, 1, 2, s, t)', String.valueOf(mixed));
        List<Object> dated = new List<Object>{ Datetime.newInstanceGmt(1970, 1, 1, 0, 0, 0), 's', Date.newInstance(2020, 1, 1) };
        dated.sort();
        Assert.areEqual('(2020-01-01 00:00:00, s, 1970-01-01 00:00:00)', String.valueOf(dated));
    }
}
