@IsTest
private class CoverageFlowTest {
    static Flow.Interview run(String name, Map<String, Object> inputs) {
        Flow.Interview interview = Flow.Interview.createInterview(name, inputs);
        interview.start();
        return interview;
    }

    static Flow.Interview basics(String who, Decimal amount) {
        return run('Cov_Basics', new Map<String, Object>{ 'who' => who, 'amount' => amount });
    }

    static FlowItem__c item(String kind) {
        FlowItem__c rec = new FlowItem__c(Name = 'Item', Kind__c = kind, Amount__c = 10);
        insert rec;
        return rec;
    }

    static FlowItem__c load(Id recId) {
        return [SELECT Id, Kind__c, Trace__c, Note__c, Amount__c, Prior__c, Flag__c, Stage__c FROM FlowItem__c WHERE Id = :recId];
    }

    @IsTest
    static void assignmentsAndFormulas() {
        Flow.Interview f = basics('Ann', 20);
        Assert.areEqual('Hello!', (String)f.getVariableValue('greeting'));
        Assert.areEqual(25, (Decimal)f.getVariableValue('total'));
        Assert.areEqual(40, (Integer)f.getVariableValue('calc'));
        Assert.areEqual('low', (String)f.getVariableValue('band'));
        Assert.areEqual('Hi Ann', (String)f.getVariableValue('tmpl'));
        Assert.areEqual(Date.newInstance(2026, 1, 3), (Date)f.getVariableValue('due'));
        Assert.areEqual(Date.today(), (Date)f.getVariableValue('today'));
    }

    @IsTest
    static void decisions() {
        Flow.Interview big = basics('Ann', 200);
        Assert.areEqual('big', (String)big.getVariableValue('size'));
        Assert.isTrue((Boolean)big.getVariableValue('wasBig'));
        Assert.areEqual('high', (String)big.getVariableValue('band'));
        Assert.areEqual('mid', (String)basics('Mid', 200).getVariableValue('size'));
        Assert.areEqual('small', (String)basics('Bob', 1).getVariableValue('size'));
    }

    @IsTest
    static void namedInterview() {
        Flow.Interview.Cov_Child f = new Flow.Interview.Cov_Child(new Map<String, Object>{ 'text' => 'abc' });
        f.start();
        Assert.areEqual('ABC', (String)f.getVariableValue('result'));
    }

    @IsTest
    static void unknownFlowAndPrivateVariables() {
        Boolean unknown = false;
        try {
            Flow.Interview.createInterview('No_Such_Flow', new Map<String, Object>());
        } catch (TypeException ex) {
            unknown = true;
        }
        Assert.isTrue(unknown);
        Boolean hidden = false;
        try {
            run('Cov_Child', new Map<String, Object>{ 'text' => 'a' }).getVariableValue('text');
        } catch (FlowException ex) {
            hidden = true;
        }
        Assert.isTrue(hidden);
    }

    @IsTest
    static void loopsAndCollections() {
        Flow.Interview f = run('Cov_Loop', new Map<String, Object>{ 'items' => new List<String>{ 'a', 'b', 'c' } });
        Assert.areEqual('abc', (String)f.getVariableValue('joined'));
        List<String> copy = (List<String>)f.getVariableValue('copy');
        Assert.areEqual('first,a,c', String.join(copy, ','));
        Assert.areEqual(3, (Decimal)f.getVariableValue('count'));
    }

    @IsTest
    static void recordElements() {
        item('doomed');
        Flow.Interview f = run('Cov_Records', new Map<String, Object>());
        Id firstId = (Id)f.getVariableValue('firstId');
        Assert.areEqual('BetaAlpha', (String)f.getVariableValue('order'));
        Assert.areEqual('Alpha', (String)f.getVariableValue('parentName'));
        Assert.areEqual(15, (Decimal)f.getVariableValue('bumped'));
        Assert.areEqual('seen', load(firstId).Note__c);
        FlowItem__c found = (FlowItem__c)f.getVariableValue('found');
        Assert.areEqual('Beta', found.Name);
        List<FlowItem__c> batch = (List<FlowItem__c>)f.getVariableValue('batch');
        Assert.areEqual(2, batch.size());
        Assert.areEqual(2, [SELECT COUNT() FROM FlowItem__c]);
    }

    @IsTest
    static void subflowsAndApexActions() {
        Flow.Interview f = run('Cov_Parent', new Map<String, Object>{ 'text' => 'xyz' });
        Assert.areEqual('XYZ', (String)f.getVariableValue('mapped'));
        Assert.areEqual('AUTOAUTO', (String)f.getVariableValue('acted'));
        Assert.areEqual(3, (Decimal)f.getVariableValue('len'));
    }

    @IsTest
    static void faultPaths() {
        String msg = (String)run('Cov_Fault', new Map<String, Object>()).getVariableValue('msg');
        Assert.isTrue(msg.contains('Banned note'), msg);
        Boolean thrown = false;
        try {
            run('Cov_Broken', new Map<String, Object>());
        } catch (FlowException ex) {
            thrown = ex.getMessage().contains('Banned note');
        }
        Assert.isTrue(thrown);
        Assert.areEqual(0, [SELECT COUNT() FROM FlowItem__c]);
    }

    @IsTest
    static void triggerOrder() {
        FlowItem__c rec = item('order');
        FlowItem__c saved = load(rec.Id);
        Assert.areEqual('FT', saved.Trace__c);
        Assert.areEqual('new', saved.Note__c);
        Assert.areEqual(0, CovFlowTrace.logsInAfterTrigger);
        FlowLog__c log = [SELECT Message__c, Item__c FROM FlowLog__c WHERE Name = 'after'];
        Assert.areEqual('FT', log.Message__c);
        Assert.areEqual(rec.Id, log.Item__c);

        saved.Amount__c = 30;
        update saved;
        saved = load(rec.Id);
        Assert.areEqual('FTFT', saved.Trace__c);
        Assert.areEqual('changed', saved.Note__c);
        Assert.areEqual(10, saved.Prior__c);
        Assert.areEqual(1, [SELECT COUNT() FROM FlowLog__c]);

        upsert new FlowItem__c(Id = rec.Id, Amount__c = 40);
        Assert.areEqual(30, load(rec.Id).Prior__c);
    }

    @IsTest
    static void entryCriteria() {
        FlowItem__c plain = item('plain');
        Assert.isNull(load(plain.Id).Trace__c);
        Assert.areEqual(false, load(item('draft').Id).Flag__c);

        FlowItem__c open = new FlowItem__c(Name = 'O', Kind__c = 'formula', Stage__c = 'Open');
        FlowItem__c closed = new FlowItem__c(Name = 'C', Kind__c = 'formula', Stage__c = 'Closed');
        insert new List<FlowItem__c>{ open, closed };
        Assert.areEqual(true, load(open.Id).Flag__c);
        Assert.areEqual(false, load(closed.Id).Flag__c);
    }

    @IsTest
    static void changedCriteria() {
        FlowItem__c rec = item('close');
        update new FlowItem__c(Id = rec.Id, Amount__c = 60);
        Assert.areEqual('Closed', load(rec.Id).Stage__c);
        update new FlowItem__c(Id = rec.Id, Stage__c = 'Open', Amount__c = 70);
        Assert.areEqual('Open', load(rec.Id).Stage__c);

        FlowItem__c watched = new FlowItem__c(Name = 'W', Kind__c = 'watch', Note__c = 'a');
        insert watched;
        update new FlowItem__c(Id = watched.Id, Amount__c = 5);
        Assert.areEqual(0, [SELECT COUNT() FROM FlowLog__c]);
        update new FlowItem__c(Id = watched.Id, Note__c = 'b');
        Assert.areEqual('a>b', [SELECT Message__c FROM FlowLog__c].Message__c);
    }

    @IsTest
    static void beforeDelete() {
        FlowItem__c rec = item('del');
        delete rec;
        Assert.areEqual(1, CovFlowTrace.deletes);
        Assert.areEqual('Item', [SELECT Message__c FROM FlowLog__c WHERE Name = 'deleted'].Message__c);
    }

    @IsTest
    static void triggerFailures() {
        String code;
        String msg;
        try {
            item('err');
        } catch (DmlException ex) {
            code = String.valueOf(ex.getDmlType(0));
            msg = ex.getDmlMessage(0);
        }
        Assert.areEqual('FIELD_CUSTOM_VALIDATION_EXCEPTION', code);
        Assert.areEqual('Not allowed Item', msg);
        try {
            item('fault');
        } catch (DmlException ex) {
            code = String.valueOf(ex.getDmlType(0));
        }
        Assert.areEqual('CANNOT_EXECUTE_FLOW_TRIGGER', code);
        Assert.areEqual(0, [SELECT COUNT() FROM FlowItem__c]);
    }
}
