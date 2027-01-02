@IsTest
private class CoverageStdCustomFieldsTest {
    private class Holder {
        public Account acct;
        public String StdCode__c;
    }

    private static Account make(String name, String code, Decimal score) {
        return new Account(Name = name, StdCode__c = code, StdScore__c = score);
    }

    private static void assertRejected(Database.SaveResult result, String code, String field) {
        Assert.isFalse(result.isSuccess(), 'expected ' + code);
        Database.Error error = result.getErrors()[0];
        Assert.areEqual(code, error.getStatusCode(), 'status code');
        Assert.areEqual(field, error.getFields()[0], 'error field');
    }

    @IsTest
    static void typedAccessAndConstructors() {
        Account acct = make('Std', 'A1', 4);
        Assert.areEqual('A1', acct.StdCode__c, 'constructor text');
        Assert.areEqual(4, acct.StdScore__c, 'constructor number');
        acct.StdScore__c = acct.StdScore__c + 1;
        acct.StdScore__c += 2;
        acct.StdFlag__c = true;
        acct.StdSince__c = Date.newInstance(2024, 5, 6);
        Assert.areEqual(7, acct.StdScore__c, 'compound assignment');
        Assert.areEqual(true, acct.StdFlag__c, 'checkbox');
        Assert.areEqual(2024, acct.StdSince__c.year(), 'date');
        Assert.areEqual('a1', acct.stdcode__c.toLowerCase(), 'case-insensitive name');
        Assert.areEqual('A1', make('X', 'A1', 1).StdCode__c, 'call receiver');
        Assert.areEqual('B2', new Account(StdCode__c = 'B2').StdCode__c, 'custom-only constructor');

        List<Account> rows = new List<Account>{ acct, new Account(StdCode__c = acct.StdCode__c + '!') };
        Assert.areEqual('A1!', rows[1].StdCode__c, 'indexed receiver');
        Map<String, Account> byCode = new Map<String, Account>{ 'k' => acct };
        byCode.get('k').StdCode__c = 'C3';
        Assert.areEqual('C3', acct.StdCode__c, 'map receiver');
        SObject generic = acct;
        Assert.areEqual('C3', ((Account) generic).StdCode__c, 'cast receiver');
        Assert.areEqual('C3', acct.clone().StdCode__c, 'clone receiver');
        Account missing = null;
        Assert.areEqual(null, missing?.StdCode__c, 'safe navigation');
        Assert.areEqual('C3', acct?.StdCode__c, 'safe navigation value');

        Holder holder = new Holder();
        holder.acct = acct;
        holder.StdCode__c = 'own';
        Assert.areEqual('C3', holder.acct.StdCode__c, 'member receiver');
        Assert.areEqual('own', holder.StdCode__c, 'apex class member untouched');

        CoverageStdLine__c line = new CoverageStdLine__c(StdScore__c = 3);
        Assert.areEqual(3, line.StdScore__c, 'shared name on custom object');
        insert acct;
        Account stored = [SELECT StdCode__c, StdScore__c, StdFlag__c, StdSince__c FROM Account WHERE Id = :acct.Id];
        Assert.areEqual('C3', stored.StdCode__c, 'stored text');
        Assert.areEqual(7, stored.StdScore__c, 'stored number');
        Assert.areEqual(true, stored.StdFlag__c, 'stored checkbox');
        Assert.areEqual(Date.newInstance(2024, 5, 6), stored.StdSince__c, 'stored date');
    }

    @IsTest
    static void activityAndObjectMetaFolders() {
        Task task = new Task(Subject = 'S', StdTopic__c = 'T');
        Event evt = new Event(Subject = 'S', StdTopic__c = 'E');
        Assert.areEqual('T', task.StdTopic__c, 'activity field on task');
        Assert.areEqual('E', evt.StdTopic__c, 'activity field on event');
        Schema.DescribeSObjectResult quick = QuickText.SObjectType.getDescribe();
        Assert.isFalse(quick.isCustom(), 'object-meta keeps standard object');
        Assert.areEqual('574', quick.getKeyPrefix(), 'key prefix kept');
    }

    @IsTest
    static void soqlFiltersSortsAndAggregates() {
        insert new List<Account>{ make('One', 'Q1', 10), make('Two', 'Q2', 30), make('Three', 'Q3', 20) };
        List<Account> rows = [SELECT StdCode__c, StdScore__c FROM Account WHERE StdScore__c > 10 ORDER BY StdScore__c DESC];
        Assert.areEqual(2, rows.size(), 'where');
        Assert.areEqual('Q2', rows[0].StdCode__c, 'order');
        Decimal bound = 20;
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE StdScore__c = :bound], 'bind');
        List<AggregateResult> totals = [SELECT SUM(StdScore__c) total, MAX(StdScore__c) top FROM Account WHERE StdCode__c LIKE 'Q%'];
        Assert.areEqual(60, totals[0].get('total'), 'sum');
        Assert.areEqual(30, totals[0].get('top'), 'max');
        List<AggregateResult> grouped = [SELECT StdCode__c code, COUNT(Id) n FROM Account WHERE StdCode__c = 'Q1' GROUP BY StdCode__c];
        Assert.areEqual('Q1', grouped[0].get('code'), 'group by');
    }

    @IsTest
    static void relationships() {
        Contact partner = new Contact(LastName = 'Partner', StdNick__c = 'Pat');
        insert partner;
        Account acct = make('Rel', 'R1', 5);
        acct.StdPartner__c = partner.Id;
        insert acct;
        CoverageStdLine__c line = new CoverageStdLine__c(Name = 'L', StdAccount__c = acct.Id, StdAmount__c = 8);
        insert line;
        acct.StdLine__c = line.Id;
        update acct;
        Contact child = new Contact(LastName = 'Child', AccountId = acct.Id, StdNick__c = 'Kid');
        insert child;

        Contact c = [SELECT Account.StdCode__c, Account.StdPartner__r.StdNick__c, StdAccountScore__c FROM Contact WHERE Id = :child.Id AND Account.StdCode__c = 'R1'];
        Assert.areEqual('R1', c.Account.StdCode__c, 'standard parent traversal');
        Assert.areEqual('Pat', c.Account.StdPartner__r.StdNick__c, 'two hops');
        Assert.areEqual(6, c.StdAccountScore__c, 'cross-object formula');

        Account a = [SELECT StdPartner__r.LastName, StdPartner__r.StdNick__c, StdLine__r.StdAmount__c, StdPartnerName__c,
            (SELECT StdAmount__c FROM StdLines__r), (SELECT StdNick__c FROM Contacts) FROM Account WHERE Id = :acct.Id];
        Assert.areEqual('Partner', a.StdPartner__r.LastName, 'custom parent traversal');
        Assert.areEqual('Pat', a.StdPartner__r.StdNick__c, 'custom field on custom parent');
        Assert.areEqual(8, a.StdLine__r.StdAmount__c, 'custom object parent');
        Assert.areEqual('Partner', a.StdPartnerName__c, 'formula over custom lookup');
        Assert.areEqual(1, a.StdLines__r.size(), 'custom children');
        Assert.areEqual(8, a.StdLines__r[0].StdAmount__c, 'custom child field');
        for (Contact kid : a.Contacts) {
            if (kid.StdNick__c != null) {
                Assert.areEqual('Kid', kid.StdNick__c, 'standard child field');
            }
        }

        Contact p = [SELECT (SELECT StdCode__c FROM StdPartnerAccounts__r) FROM Contact WHERE Id = :partner.Id];
        List<Account> partnered = p.StdPartnerAccounts__r;
        Assert.areEqual('R1', partnered[0].StdCode__c, 'standard child over custom lookup');

        CoverageStdLine__c l = [SELECT StdAccount__r.StdCode__c, StdParentCode__c, (SELECT StdCode__c FROM StdAccounts__r) FROM CoverageStdLine__c WHERE Id = :line.Id];
        Assert.areEqual('R1', l.StdAccount__r.StdCode__c, 'custom to standard');
        Assert.areEqual('R1', l.StdParentCode__c, 'formula from custom to standard');
        Assert.areEqual('R1', l.StdAccounts__r[0].StdCode__c, 'standard children of custom object');

        Boolean described = false;
        for (Schema.ChildRelationship rel : Contact.SObjectType.getDescribe().getChildRelationships()) {
            if (rel.getRelationshipName() == 'StdPartnerAccounts__r') {
                described = true;
                Assert.areEqual('Account', rel.getChildSObject().getDescribe().getName(), 'child object');
            }
        }
        Assert.isTrue(described, 'described child relationship');
    }

    @IsTest
    static void describeMetadata() {
        Schema.DescribeSObjectResult describe = Account.SObjectType.getDescribe();
        Assert.isFalse(describe.isCustom(), 'account stays standard');
        Assert.areEqual('001', describe.getKeyPrefix(), 'prefix');
        Assert.isTrue(describe.fields.getMap().containsKey('Industry'), 'standard fields kept');
        Schema.DescribeFieldResult code = Account.StdCode__c.getDescribe();
        Assert.areEqual('Std Code', code.getLabel(), 'label');
        Assert.areEqual(10, code.getLength(), 'length');
        Assert.areEqual('Code help', code.getInlineHelpText(), 'help');
        Assert.isTrue(code.isCustom() && code.isExternalID() && code.isUnique(), 'flags');
        Assert.areEqual(Schema.DisplayType.DOUBLE, Schema.SObjectType.Account.fields.StdScore__c.getType(), 'fields token');
        Assert.isTrue(Schema.Account.StdDouble__c.getDescribe().isCalculated(), 'formula token');
        Assert.areEqual('StdPartner__r', Account.StdPartner__c.getDescribe().getRelationshipName(), 'relationship name');
    }

    @IsTest
    static void formulasAndRollups() {
        Account acct = make('Roll', 'U1', 6);
        insert acct;
        insert new List<CoverageStdLine__c>{
            new CoverageStdLine__c(StdAccount__c = acct.Id, StdAmount__c = 2),
            new CoverageStdLine__c(StdAccount__c = acct.Id, StdAmount__c = 3)
        };
        insert new List<Opportunity>{
            new Opportunity(Name = 'O1', AccountId = acct.Id, StageName = 'Prospecting', Amount = 100, CloseDate = Date.newInstance(2025, 1, 1)),
            new Opportunity(Name = 'O2', AccountId = acct.Id, StageName = 'Qualification', Amount = 50, CloseDate = Date.newInstance(2025, 3, 1))
        };
        Account a = [SELECT StdDouble__c, StdLineSum__c, StdOppSum__c, StdLastClose__c, StdOppCount__c FROM Account WHERE Id = :acct.Id];
        Assert.areEqual(12, a.StdDouble__c, 'formula');
        Assert.areEqual(5, a.StdLineSum__c, 'custom rollup');
        Assert.areEqual(150, a.StdOppSum__c, 'standard rollup');
        Assert.areEqual(Date.newInstance(2025, 3, 1), a.StdLastClose__c, 'date rollup');
        Assert.areEqual(1, a.StdOppCount__c, 'filtered count');
    }

    @IsTest
    static void validationAndConstraints() {
        assertRejected(Database.insert(make('Bad', 'V1', -1), false), 'FIELD_CUSTOM_VALIDATION_EXCEPTION', 'StdScore__c');
        assertRejected(Database.insert(make('Long', 'ABCDEFGHIJK', 1), false), 'STRING_TOO_LONG', 'StdCode__c');
        Account good = make('Good', 'V2', 1);
        insert good;
        assertRejected(Database.insert(make('Dup', 'v2', 1), false), 'DUPLICATE_VALUE', 'StdCode__c');
        good.StdScore__c = -5;
        assertRejected(Database.update(good, false), 'FIELD_CUSTOM_VALIDATION_EXCEPTION', 'StdScore__c');

        assertRejected(Database.insert(new QuickText(Name = 'Q', Message = 'm'), false), 'REQUIRED_FIELD_MISSING', 'StdKey__c');
        QuickText q = new QuickText(Name = 'Q', Message = 'm', StdKey__c = 'k1');
        insert q;
        QuickText stored = [SELECT StdMaker__c, StdSeq__c, StdTier__c FROM QuickText WHERE Id = :q.Id];
        Assert.areEqual('Acme', stored.StdMaker__c, 'default');
        Assert.areEqual('Q-001', stored.StdSeq__c, 'auto number');
        Assert.areEqual('ZINC', stored.StdTier__c, 'global value set default');
        QuickText triggered = new QuickText(Name = 'T', Message = 'm', StdKey__c = 'trg');
        insert triggered;
        QuickText direct = new QuickText(Name = 'D', Message = 'm', StdKey__c = 'dyn');
        insert direct;
        Assert.areEqual('Trigger', [SELECT StdMaker__c FROM QuickText WHERE Id = :triggered.Id].StdMaker__c, 'trigger access');
        Assert.areEqual('Dynamic', [SELECT StdMaker__c FROM QuickText WHERE Id = :direct.Id].StdMaker__c, 'trigger.new access');
    }

    @IsTest
    static void externalIdUpsert() {
        Account first = make('Up', 'E1', 1);
        upsert first StdCode__c;
        Account second = new Account(StdCode__c = 'E1', StdScore__c = 9);
        upsert second Account.StdCode__c;
        Assert.areEqual(first.Id, second.Id, 'statement upsert');
        Database.UpsertResult result = Database.upsert(new Account(StdCode__c = 'E1', StdScore__c = 11), Account.StdCode__c);
        Assert.isFalse(result.isCreated(), 'database upsert');
        Assert.areEqual(11, [SELECT StdScore__c FROM Account WHERE Id = :first.Id].StdScore__c, 'updated');
    }

    @IsTest
    static void jsonRoundTrip() {
        Account acct = make('Json', 'J1', 3);
        acct.StdSince__c = Date.newInstance(2024, 1, 2);
        String body = JSON.serialize(acct);
        Assert.isTrue(body.contains('"StdCode__c":"J1"'), body);
        Account back = (Account) JSON.deserialize(body, Account.class);
        Assert.areEqual('J1', back.StdCode__c, 'text');
        Assert.areEqual(3, back.StdScore__c, 'number');
        Assert.areEqual(acct.StdSince__c, back.StdSince__c, 'date');
        Account strict = (Account) JSON.deserializeStrict('{"StdCode__c":"S1","StdFlag__c":true}', Account.class);
        Assert.areEqual(true, strict.StdFlag__c, 'strict');
        List<Account> many = (List<Account>) JSON.deserialize('[{"StdCode__c":"L1"}]', List<Account>.class);
        Assert.areEqual('L1', many[0].StdCode__c, 'list');
    }

    @IsTest
    static void globalValueSets() {
        for (Schema.SObjectField token : new List<Schema.SObjectField>{ Account.StdRegion__c, CoverageStdLine__c.StdRegion__c }) {
            Schema.DescribeFieldResult field = token.getDescribe();
            Assert.isTrue(field.isRestrictedPicklist(), 'restricted');
            List<Schema.PicklistEntry> entries = field.getPicklistValues();
            Assert.areEqual(2, entries.size(), 'active entries');
            Assert.areEqual('WEST', entries[0].getValue(), 'value');
            Assert.areEqual('Western', entries[0].getLabel(), 'label');
        }
        List<Schema.PicklistEntry> tiers = CoverageStdLine__c.StdTier__c.getDescribe().getPicklistValues();
        Assert.areEqual('GOLD', tiers[0].getValue(), 'sorted');
        Assert.isTrue(tiers[1].isDefaultValue(), 'default entry');
        Assert.isTrue(CoverageStdLine__c.StdTier__c.getDescribe().isRestrictedPicklist(), 'global sets are restricted');
        assertRejected(Database.insert(new Account(Name = 'G', StdRegion__c = 'NORTH'), false), 'INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST', 'StdRegion__c');
        Account ok = new Account(Name = 'G', StdRegion__c = 'EAST', StdRegions__c = 'WEST;EAST');
        insert ok;
        assertRejected(Database.insert(new CoverageStdLine__c(StdAccount__c = ok.Id, StdRegion__c = 'NORTH'), false), 'INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST', 'StdRegion__c');
        CoverageStdLine__c line = new CoverageStdLine__c(StdAccount__c = ok.Id, StdRegion__c = 'WEST');
        insert line;
        Assert.areEqual('ZINC', [SELECT StdTier__c FROM CoverageStdLine__c WHERE Id = :line.Id].StdTier__c, 'custom default');
    }
}
