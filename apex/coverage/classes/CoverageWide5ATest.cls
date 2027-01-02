@IsTest
private class CoverageWide5ATest {
    enum Type { ONE }
    interface Printable { String toString(); }
    class Plain implements Printable { }
    class Holder { String test; Holder kid; }
    class ByText implements System.Comparator<String> {
        public Integer compare(String a, String b) { return a.compareTo(b); }
    }

    class Log { String last; Log child; void addError(String a, String b) { last = a + b; } void run() { this.child.addError('a', 'b'); } }

    static String probe(Object o) {
        try { Account a = (Account) o; } catch (Exception e) { return e.getMessage(); }
        return null;
    }

    static Integer size(List<Object> items) { return items == null ? -1 : items.size(); }

    static String pick(HttpRequest httpRequest) {
        HttpRequest.setMethod('POST');
        return httpRequest.getMethod();
    }

    static @IsTest void languageShapes() {
        Printable p = new Plain();
        Assert.isTrue(p.toString().contains('Plain'));
        Assert.areEqual('POST', pick(new HttpRequest()));
        Assert.areEqual(-1, size((List<Account>) null));
        Map<String, List<Object>> grouped = new Map<String, List<Object>>{ 'a' => new List<String>{ 'x' } };
        Assert.areEqual(1, grouped.get('a').size());
        List<String> words = new List<String>{ 'one', 'two' };
        Assert.areEqual('two', words['abc'.indexOf('b')]);
        Assert.areEqual(3, 'abc'.length ());
        Integer total = 0;
        for (Integer i = 0; i < 2; i++) { total += i; }
        Integer i = 5;
        Assert.areEqual(6, total + i);
        Object a = words;
        Boolean same = false;
        if (total > 0) same = a === words;
        Assert.isTrue(same);
        System.Comparator<Object> c = (System.Comparator<Object>) new ByText();
        Assert.isTrue(c.compare('a', 'b') < 0);
    }

    @IsTest static void moreShapes() {
        Assert.areEqual('Account', '' + Account.class);
        Log l = new Log();
        l.child = new Log();
        l.run();
        Assert.areEqual('ab', l.child.last);
        List<Object> rows = new List<Account>();
        Assert.areEqual('Invalid conversion from runtime type List<Account> to Account', probe(rows));
        Assert.isTrue(Double.valueOf('Infinity') > 1);
        Assert.isTrue(Event.Subject.getDescribe().isNameField());
        String message;
        try { EncodingUtil.base64Decode('!'); } catch (StringException e) { message = e.getMessage(); }
        Assert.areEqual('Unrecognized base64 character: !', message);
        SObject a = new Account();
        try { a.put('not a field', 'x'); } catch (SObjectException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid field not a field for Account', message);
        Account x = new Account(Name = 'x');
        Account y = new Account(Name = 'y');
        insert new List<Account>{ x, y };
        List<String> merged = Database.merge(x, y).mergedRecordIds;
        Assert.areEqual(1, merged.size());
        Database.LeadConvert lc = new Database.LeadConvert();
        lc.leadId = '00Q000000000001';
        Assert.areEqual(lc.getLeadId(), lc.leadId);
    }

    @IsTest static void labels() {
        Assert.areEqual('Hello coverage', System.Label.get('', 'CoverageGreeting'));
        Assert.areEqual('Hello coverage', Label.get('', 'CoverageGreeting', 'en_US'));
        Assert.isTrue(Label.translationExists('', 'CoverageGreeting', 'en_US'));
        String message;
        try { Label.get(null, 'NoSuchLabelXyz'); } catch (InvalidParameterValueException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid or non-existent label: NoSuchLabelXyz', message);
    }

    @IsTest static void standardLibrary() {
        Assert.areEqual('', 'abc'.left(-1));
        Assert.areEqual('', 'abc'.right(-1));
        Assert.isNull(new HttpRequest().getMethod());
        Assert.areEqual('System.HttpRequest[Endpoint=null, Method=null]', String.valueOf(new HttpRequest()));
        Assert.areEqual('System.HttpResponse[Status=null, StatusCode=0]', String.valueOf(new HttpResponse()));
        Assert.areEqual('x Contact:{FirstName=a}', String.format('x {0}', new List<Object>{ new Contact(FirstName = 'a') }));
        Assert.areEqual('DECIMAL', Schema.SoapType.DECIMAL.name());
        String message;
        try { LoggingLevel.valueOf(null); } catch (NoSuchElementException e) { message = e.getMessage(); }
        Assert.areEqual('No enum value found called null', message);
        try { Pattern.compile('*'); } catch (StringException e) { message = e.getMessage(); }
        Assert.isTrue(message.startsWith('Invalid regex: Dangling meta character \'*\' near index 0'));
        try { JSON.serialize(JSON.createParser('{}')); } catch (JSONException e) { message = e.getMessage(); }
        Assert.isTrue(message.startsWith('Type unsupported in JSON'));
        try { JSON.deserialize('{"kid":{"test":"a","TEST":"b"}}', Holder.class); } catch (JSONException e) { message = e.getMessage(); }
        Assert.areEqual('Duplicate field: CoverageWide5ATest.Holder.TEST', message);
        Assert.isNotNull(JSON.deserialize('{"zz":"a","zz":"b"}', Holder.class));
    }

    @IsTest static void conversions() {
        String message;
        try { List<Id> ids = (List<Id>) new List<String>{ 'abc' }; } catch (StringException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid id: abc', message);
        Object o = new List<Account>();
        try { Account a = (Account) o; } catch (TypeException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid conversion from runtime type List<Account> to Account', message);
        o = 'a';
        try { Set<Object> s = (Set<Object>) o; } catch (TypeException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid conversion from runtime type String to Set<ANY>', message);
        Assert.isNotNull(Flow.Interview.createInterview('Cov_Email', new Map<String, String>()));
    }

    @IsTest static void records() {
        Account a = new Account(Name = 'x', Industry = ' technology ');
        insert a;
        Assert.areEqual('Technology', [SELECT Industry FROM Account WHERE Id = :a.Id].Industry);
        Assert.areEqual(Schema.DisplayType.COMBOBOX, Task.Subject.getDescribe().getType());
        Assert.isFalse(Contact.Description.getDescribe().isFilterable());
    }
}
