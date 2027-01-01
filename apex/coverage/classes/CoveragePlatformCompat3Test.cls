@IsTest
private class CoveragePlatformCompat3Test {
    @IsTest
    static void assignmentRuleIdIsText() {
        Database.DMLOptions options = new Database.DMLOptions();
        options.assignmentRuleHeader.assignmentRuleId = '1234';
        Assert.areEqual('1234', options.assignmentRuleHeader.assignmentRuleId);
    }

    @IsTest
    static void newResponseHasEmptyBody() {
        Assert.areEqual('', new HttpResponse().getBody());
    }

    @IsTest
    static void idInTextFieldReadsAsText() {
        Account a = new Account(Name = 'A');
        insert a;
        a.put('Description', a.Id);
        Assert.areEqual(String.valueOf(a.Id), a.Description);
    }

    @IsTest
    static void bindMayTouchItsOperator() {
        Account a = new Account(Name = 'A');
        insert a;
        Set<Id> ids = new Set<Id>{ a.Id };
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Id in:ids].size());
        Assert.areEqual(1, Database.query('SELECT Id FROM Account WHERE Id in:ids').size());
    }

    @IsTest
    static void aliasedToLabel() {
        Opportunity o = new Opportunity(Name = 'O', StageName = 'New', CloseDate = Date.today());
        insert o;
        SObject row = Database.query('SELECT toLabel(StageName) stage FROM Opportunity');
        Assert.areEqual('New', row.get('stage'));
        row = Database.query('SELECT toLabel(StageName) stage, Id FROM Opportunity');
        Assert.areEqual('New', row.get('stage'));
        row = Database.query('SELECT  TOLABEL(StageName)stage FROM Opportunity LIMIT 1');
        Assert.areEqual('New', row.get('stage'));
    }

    @IsTest
    static void derivedStandardFields() {
        Assert.isFalse(Case.ContactEmail.getDescribe().isUpdateable());
        Assert.isTrue(Case.Subject.getDescribe().isUpdateable());
        Assert.isTrue(WorkOrder.LineItemCount.getDescribe().isCalculated());
        WorkOrder w = new WorkOrder();
        insert w;
        insert new List<WorkOrderLineItem>{ new WorkOrderLineItem(WorkOrderId = w.Id), new WorkOrderLineItem(WorkOrderId = w.Id) };
        Assert.areEqual(2, [SELECT LineItemCount FROM WorkOrder WHERE Id = :w.Id].LineItemCount);
    }

    class Holder { Double p; }

    @IsTest
    static void newRequestHasEmptyBody() {
        Assert.areEqual('', new HttpRequest().getBody());
    }

    @IsTest
    static void base64IgnoresInnerPadding() {
        Assert.areEqual('610620', EncodingUtil.convertToHex(EncodingUtil.base64Decode('YQ==Yg==')));
        Assert.areEqual('61', EncodingUtil.convertToHex(EncodingUtil.base64Decode('YQ===')));
    }

    @IsTest
    static void doublesCompareAndSerialize() {
        Holder h = (Holder) JSON.deserialize('{"p":0.039788953959941864}', Holder.class);
        Assert.isTrue(h.p == 0.039788953959941864);
        Assert.areEqual(0.039788953959941864, h.p);
        Assert.areEqual('{"p":0.039788953959941864}', JSON.serialize(h));
        Map<String, String> forms = new Map<String, String>{
            '2.2528473E-4' => '2.2528473E-4', '0.0001' => '1.0E-4', '12345678.5' => '1.23456785E7',
            '-0.00025' => '-2.5E-4', '100' => '100.0', '2.50' => '2.5', '0.001' => '0.001'
        };
        for (String input : forms.keySet()) {
            Assert.areEqual('{"p":' + forms.get(input) + '}', JSON.serialize(JSON.deserialize('{"p":' + input + '}', Holder.class)));
        }
    }

    @IsTest
    static void unsetStandardFlagMatchesFalse() {
        insert new Lead(LastName = 'L', Company = 'C');
        Assert.areEqual(1, [SELECT COUNT() FROM Lead WHERE IsConverted = false]);
        Assert.areEqual(1, Database.query('SELECT Id FROM Lead WHERE (LastName = \'L\') AND (IsConverted = false)').size());
        Assert.areEqual(0, [SELECT COUNT() FROM Lead WHERE IsConverted != false]);
    }

    @IsTest
    static void batchScheduledFromFinishStaysQueued() {
        Test.startTest();
        Database.executeBatch(new CoverageChainedBatch(0));
        Test.stopTest();
        Assert.areEqual(1, [SELECT COUNT() FROM Account]);
    }

    @IsTest
    static void emptyJsonHasNoTokens() {
        Assert.isNull(JSON.createParser('').nextToken());
        Assert.isNull(JSON.createParser(' ').nextToken());
    }

    @IsTest
    static void binaryRequestBody() {
        HttpRequest request = new HttpRequest();
        request.setBodyAsBlob(EncodingUtil.convertFromHex('ff00fe'));
        Assert.areEqual('ff00fe', EncodingUtil.convertToHex(request.getBodyAsBlob()));
        Assert.areEqual(3, request.getBody().length());
    }

    @IsTest
    static void locationRecordByName() {
        Type t = Type.forName('Schema.Location');
        SObject record = (SObject) JSON.deserialize('{"Name":"x"}', t);
        insert new List<SObject>{ record };
        Assert.isNotNull(record.Id);
    }
}
