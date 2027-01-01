@IsTest
private class CoverageBlockerCompat2Test {
    enum Mode { FAST, SLOW }

    static String cached = 'field';
    static Map<String, String> Results = new Map<String, String>{ 'k' => 'outer' };

    class Reader {
        String read() {
            String results = Results.get('k');
            return results;
        }
    }

    class Gate {
        private Boolean isOpen;
        Gate(Boolean isOpen) { this.isOpen = isOpen; }
        Boolean isOpen() { return this.isOpen; }
    }

    virtual class Store {
        protected Map<String, Object> values;
        protected final String label;
        Store(Map<String, Object> values) { this.values = values; }
        Store() {}
    }

    class TextStore extends Store {
        TextStore(Map<String, String> values) { super(values); }
        TextStore(String label) {
            super();
            this.label = label;
        }
        List<Object> values() { return values.values(); }
    }

    class Runner {
        Mode mode;
        Runner(Mode mode) { this.mode = mode; }
        Runner() { this(null); }
    }

    class Repo {
        AccessLevel level {
            get {
                level = level ?? AccessLevel.SYSTEM_MODE;
                return level;
            }
            set;
        }
    }

    class Holder { Mode mode; }

    static String shadow() {
        if (cached != null && cached == 'other') {
            return cached;
        }
        String cached;
        cached = 'local';
        return cached;
    }

    static String shadowEarly() {
        if (cached != null) {
            return cached;
        }
        String cached;
        cached = 'local';
        return cached;
    }

    static String describe(Schema.SObjectType sobjectType) {
        return SObjectType.getDescribe().getName();
    }

    static Mode parse(String text) {
        return String.isBlank(text) ? null : Mode.valueOf(text);
    }

    static String pick(Mode mode) {
        switch on mode {
            when FAST { return 'fast'; }
            when SLOW { return 'slow'; }
            when else { return 'none'; }
        }
    }

    static String take(Id recordId) { return 'id'; }
    static String take(SObject record) { return 'record'; }
    static String take(Map<Id, SObject> records) { return 'map'; }
    static String take(System.Iterable<Id> ids) { return 'ids'; }

    static String batch(Runner a, Runner b) { return 'pair'; }
    static String batch(List<Object> items, Mode mode) { return 'list' + items.size(); }

    static Integer count(System.Iterable<Object> items) {
        Integer n = 0;
        for (Object item : items) n++;
        return n;
    }

    @IsTest
    static void resolvesShadowedNames() {
        Assert.areEqual('local', shadow());
        Assert.areEqual('field', shadowEarly());
        Assert.areEqual('outer', new Reader().read());
        Assert.areEqual('Account', describe(Account.SObjectType));
    }

    @IsTest
    static void separatesFieldsFromMethods() {
        Gate gate = new Gate(false);
        Assert.isFalse(gate.isOpen());
        gate.isOpen = true;
        Assert.isTrue(gate.isOpen());
        TextStore store = new TextStore(new Map<String, String>{ 'a' => 'b' });
        Assert.areEqual(1, store.values().size());
        Assert.areEqual('x', new TextStore('x').label);
    }

    @IsTest
    static void reassignsLoopVariables() {
        Map<String, List<String>> groups = new Map<String, List<String>>{ 'g' => new List<String>{ ' a ', 'b ' } };
        String joined = '';
        for (String item : groups.get('g')) {
            item = item.trim();
            joined += item;
        }
        Assert.areEqual('ab', joined);
    }

    @IsTest
    static void userEnumsAreNullable() {
        Runner runner = new Runner();
        Assert.isNull(runner.mode);
        Assert.isNull(new Runner((Mode) null).mode);
        Assert.isNull(parse(''));
        Assert.areEqual(Mode.SLOW, parse('SLOW'));
        Holder holder = new Holder();
        Mode unset = holder?.mode;
        Assert.isNull(unset);
        Assert.areEqual(Mode.FAST, unset ?? Mode.FAST);
        Assert.areEqual('none', pick(null));
        Assert.areEqual('slow', pick(Mode.SLOW));
        List<Mode> all = Mode.values();
        Assert.areEqual(2, all.size());
        Map<Mode, String> names = new Map<Mode, String>{ Mode.FAST => 'f' };
        Assert.areEqual('f', names.get(Mode.FAST));
        Map<Mode, Mode> flip = new Map<Mode, Mode>{ Mode.FAST => Mode.SLOW };
        Assert.areEqual(Mode.SLOW, flip.get(Mode.FAST));
        Map<String, Mode> byName = new Map<String, Mode>{ 'f' => Mode.FAST };
        Assert.areEqual(Mode.FAST, byName.get('f'));
        Mode mode = Mode.SLOW;
        Assert.areEqual('SLOW', mode.name());
        Assert.areEqual('SLOW', mode.toString());
        Assert.areEqual(1, mode.ordinal());
        Assert.isTrue(mode.equals(Mode.SLOW));
        Assert.isTrue(mode.compareTo(Mode.FAST) > 0);
        holder.mode = Mode.SLOW;
        Holder copy = (Holder) JSON.deserialize(JSON.serialize(holder), Holder.class);
        Assert.areEqual(Mode.SLOW, copy.mode);
    }

    @IsTest
    static void systemEnumsAreNullable() {
        TriggerOperation op = null;
        op = op ?? TriggerOperation.BEFORE_INSERT;
        Assert.areEqual(TriggerOperation.BEFORE_INSERT, op);
        Repo repo = new Repo();
        Assert.areEqual(AccessLevel.SYSTEM_MODE, repo.level);
        Assert.areEqual(0, Database.countQuery('SELECT COUNT() FROM Account', repo.level));
        Assert.areEqual(0, Database.query('SELECT Id FROM Account', repo.level).size());
        Database.insert(new Account(Name = 'a'), repo.level);
        JSONParser parser = JSON.createParser('{}');
        JSONToken token = parser.getCurrentToken();
        Assert.isNull(token);
        Schema.DescribeFieldResult field = Account.Name.getDescribe();
        Schema.DisplayType type = field?.getType();
        Assert.areEqual(Schema.DisplayType.STRING, type);
        LoggingLevel level = LoggingLevel.INFO;
        System.debug(level, 'hello');
        RoundingMode rounding = RoundingMode.UP;
        Decimal amount = 1.21;
        Assert.areEqual(1.3, amount.setScale(1, rounding));
    }

    @IsTest
    static void convertsCollectionsAcrossOverloads() {
        Assert.areEqual('map', take(new Map<Id, Account>()));
        Assert.areEqual('list1', batch(new List<Runner>{ new Runner() }, Mode.FAST));
        Assert.areEqual(2, count(new Set<String>{ 'a', 'b' }));
        Assert.areEqual(1, count(new List<String>{ 'a' }));
        EventBus.ChangeEventHeader header = new EventBus.ChangeEventHeader();
        header.recordIds = new List<Id>{ UserInfo.getUserId() };
        List<Id> ids = new List<Id>();
        ids.addAll(header.getRecordIds());
        Assert.areEqual(UserInfo.getUserId(), ids[0]);
    }

    @IsTest
    static void handlesPlatformShapes() {
        QueueSobject queue = new QueueSobject(SObjectType = 'Case');
        Assert.areEqual('Case', queue.SObjectType);
        Account one = new Account(Name = 'one');
        insert one;
        Account found = (Account) Database.query('SELECT Id, Name FROM Account');
        Assert.areEqual(one.Id, found.Id);
        AggregateResult total = [SELECT COUNT(Id) n FROM Account];
        Assert.areEqual('record', take(total));
        FlowDefinitionView view = new FlowDefinitionView();
        String author = view.LastModifiedBy;
        Assert.isNull(author);
        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setToAddresses(new List<String>{ 'a@example.com' });
        mail.setSubject('s');
        mail.setPlainTextBody('b');
        List<Messaging.SendEmailResult> sent = Messaging.sendEmail(new List<Messaging.SingleEmailMessage>{ mail });
        Assert.areEqual(1, sent.size());
    }
}
