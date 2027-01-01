@IsTest
private class CoveragePlatformApi2Test {
    public class Counter implements Iterable<Integer>, Iterator<Integer> {
        Integer i = 0;
        public Iterator<Integer> iterator() { return this; }
        public Boolean hasNext() { return i < 3; }
        public Integer next() { return ++i; }
    }

    public class Mailer implements Messaging.InboundEmailHandler {
        public Messaging.InboundEmailResult handleInboundEmail(Messaging.InboundEmail email, Messaging.InboundEnvelope env) {
            Messaging.InboundEmailResult r = new Messaging.InboundEmailresult();
            r.message = env.toAddress + ':' + email.subject + ':' + email.binaryAttachments[0].fileName;
            return r;
        }
    }

    global class Ctx {
        global String label;
        global Integer qty;
        global Account acct;
    }

    String low = 'apple';
    String high() { return 'Banana'; }

    @IsTest
    static void customShares() {
        Api2Doc__c doc = new Api2Doc__c(Name = 'd');
        insert doc;
        Assert.areEqual('Reviewer__c', Schema.Api2Doc__Share.RowCause.Reviewer__c);
        Assert.areEqual('Manual', Schema.Api2Doc__Share.RowCause.Manual);
        insert new Api2Doc__Share(ParentId = doc.Id, UserOrGroupId = UserInfo.getUserId(), AccessLevel = 'Read',
            RowCause = Schema.Api2Doc__Share.RowCause.Reviewer__c);
        List<Api2Doc__Share> rows = [SELECT ParentId, UserOrGroupId, AccessLevel, RowCause, Parent.Name FROM Api2Doc__Share WHERE ParentId = :doc.Id];
        Assert.areEqual(1, rows.size());
        Assert.areEqual('Read', rows[0].AccessLevel);
        Assert.areEqual(Schema.Api2Doc__Share.RowCause.Reviewer__c, rows[0].RowCause);
        Assert.areEqual(UserInfo.getUserId(), rows[0].UserOrGroupId);
        Assert.areEqual('d', rows[0].Parent.Name);
        List<PicklistEntry> entries = Schema.Api2Doc__Share.RowCause.getDescribe().getPicklistValues();
        Boolean found = false;
        for (PicklistEntry e : entries) if (e.getValue() == 'Reviewer__c' && e.getLabel() == 'Document Reviewer') found = true;
        Assert.isTrue(found);
    }

    @IsTest
    static void foreachOverIterable() {
        Iterable<String> items = new List<String>{ 'a', 'b' };
        String seen = '';
        for (String s : items) seen += s;
        Assert.areEqual('ab', seen);
        Iterable<String> unique = new Set<String>{ 'c' };
        for (String s : unique) seen += s;
        Assert.areEqual('abc', seen);
        Integer total = 0;
        for (Integer n : new Counter()) total += n;
        Assert.areEqual(6, total);
    }

    @IsTest
    static void email() {
        Messaging.SingleEmailMessage single = new Messaging.SingleEmailMessage();
        single.setToAddresses(new List<String>{ 'a@example.com' });
        single.setSubject('s');
        single.setPlainTextBody('b');
        Messaging.Email base = single;
        base.setReplyTo('r@example.com');
        base.setSaveAsActivity(false);
        Assert.areEqual('r@example.com', single.getReplyTo());
        Assert.isFalse(base.getSaveAsActivity());
        Messaging.SendEmailResult[] sent = Messaging.sendEmail(new List<Messaging.Email>{ base });
        Assert.isTrue(sent[0].success);

        Messaging.InboundEmail inbound = new Messaging.inboundEmail();
        inbound.subject = 'Hi';
        Messaging.InboundEmail.BinaryAttachment att = new Messaging.InboundEmail.BinaryAttachment();
        att.filename = 'f.bin';
        att.body = Blob.valueOf('x');
        inbound.binaryAttachments = new List<Messaging.InboundEmail.BinaryAttachment>{ att };
        Messaging.InboundEnvelope env = new Messaging.InboundEnvelope();
        env.toAddress = 'in@example.com';
        Messaging.InboundEmailHandler handler = new Mailer();
        Messaging.InboundEmailResult r = handler.handleInboundEmail(inbound, env);
        Assert.isTrue(r.success);
        Assert.areEqual('in@example.com:Hi:f.bin', r.message);
    }

    @IsTest
    static void formulas() {
        FormulaEval.FormulaInstance t = Formula.builder().withType(Schema.Account.class)
            .withReturnType(FormulaEval.FormulaReturnType.STRING)
            .withGlobalVariables(FormulaEval.FormulaGlobal.values())
            .withFormula('{!$Label.CoverageGreeting}, {!name}!')
            .parseAsTemplate(true).build();
        Assert.areEqual('Hello coverage, Acme!', (String) t.evaluate(new Account(Name = 'Acme')));

        Ctx c = new Ctx();
        c.label = 'x';
        c.qty = 5;
        c.acct = new Account(Name = 'Acme');
        FormulaEval.FormulaInstance g = Formula.builder().withType(Ctx.class)
            .withReturnType(FormulaEval.FormulaReturnType.Boolean)
            .withFormula('AND(qty > 3, acct.Name = "Acme")').build();
        Assert.isTrue((Boolean) g.evaluate(c));

        Boolean failed = false;
        try {
            Formula.builder().withType(Ctx.class).withReturnType(FormulaEval.FormulaReturnType.STRING).withFormula('nope').build();
        } catch (FormulaValidationException e) { failed = true; }
        Assert.isTrue(failed);

        List<FormulaRecalcResult> recalculated = Formula.recalculateFormulas(new List<Account>{ c.acct });
        Assert.isTrue(recalculated[0].isSuccess());
    }

    @IsTest
    static void credentials() {
        ConnectApi.ExternalCredentialPrincipalInput p = new ConnectApi.ExternalCredentialPrincipalInput();
        p.principalName = 'Dev';
        p.principalType = ConnectApi.CredentialPrincipalType.NamedPrincipal;
        p.sequenceNumber = 1;
        ConnectApi.ExternalCredentialInput ec = new ConnectApi.ExternalCredentialInput();
        ec.developerName = 'Ext';
        ec.masterLabel = 'Ext';
        ec.authenticationProtocol = ConnectApi.CredentialAuthenticationProtocol.Custom;
        ec.principals = new List<ConnectApi.ExternalCredentialPrincipalInput>{ p };
        ConnectApi.ExternalCredential created = ConnectApi.NamedCredentials.createExternalCredential(ec);
        Assert.isNotNull(created.principals[0].id);

        ConnectApi.ExternalCredentialInput link = new ConnectApi.ExternalCredentialInput();
        link.developerName = created.DeveloperName;
        ConnectApi.NamedCredentialInput nc = new ConnectApi.NamedCredentialInput();
        nc.developerName = 'Nc';
        nc.masterLabel = 'Nc';
        nc.type = ConnectApi.NamedCredentialType.SecuredEndpoint;
        nc.calloutUrl = 'https://example.com';
        nc.externalCredentials = new List<ConnectApi.ExternalCredentialInput>{ link };
        nc.calloutOptions = new ConnectApi.NamedCredentialCalloutOptionsInput();
        nc.calloutOptions.generateAuthorizationHeader = true;
        ConnectApi.NamedCredentials.createNamedCredential(nc);
        ConnectApi.NamedCredential got = ConnectApi.NamedCredentials.getNamedCredential('Nc');
        Assert.areEqual('https://example.com', got.calloutUrl);
        Assert.isTrue(got.calloutOptions.generateAuthorizationHeader);
        Assert.areEqual(1, ConnectApi.NamedCredentials.getExternalCredential('Ext').relatedNamedCredentials.size());
        Assert.areEqual(1, ConnectApi.NamedCredentials.getNamedCredentials().namedCredentials.size());

        ConnectApi.CredentialValueInput v = new ConnectApi.CredentialValueInput();
        v.value = 'secret';
        v.encrypted = true;
        ConnectApi.CredentialInput ci = new ConnectApi.CredentialInput();
        ci.externalCredential = 'Ext';
        ci.principalName = 'Dev';
        ci.principalType = ConnectApi.CredentialPrincipalType.NamedPrincipal;
        ci.authenticationProtocol = ConnectApi.CredentialAuthenticationProtocol.Custom;
        ci.credentials = new Map<String, ConnectApi.CredentialValueInput>{ 'key' => v };
        ConnectApi.NamedCredentials.createCredential(ci);
        ConnectApi.Credential cred = ConnectApi.NamedCredentials.getCredential('Ext', 'Dev', ConnectApi.CredentialPrincipalType.NamedPrincipal);
        Assert.isNull(cred.credentials.get('key').value);
        Assert.areEqual(ConnectApi.CredentialAuthenticationStatus.Configured, cred.authenticationStatus);
    }

    @IsTest
    static void stringComparison() {
        CoveragePlatformApi2Test o = new CoveragePlatformApi2Test();
        Assert.isTrue(o.low < o.high());
        Assert.isTrue(o.high() >= o.low);
        Assert.areEqual('yes', o.high() + 's' > o.low ? 'yes' : 'no');
        Id first = '001000000000001AAA';
        Id second = '001000000000002AAA';
        Assert.isTrue(first < second);
        Account a = new Account(Name = 'Zed');
        Assert.isTrue(a.Name > o.high() && 1 < 2);
    }

    @IsTest
    static void dataWeave() {
        DataWeave.Script s = new DataWeaveScriptResource.api2Hello();
        Assert.areEqual('"Hello World"', s.execute(new Map<String, Object>()).getValueAsString());
        DataWeave.Result r = DataWeave.Script.createScript('api2Csv').execute(new Map<String, Object>{ 'payload' => 'name,keep\nann,yes\nbob,no\n' });
        Assert.areEqual('[\n  {\n    "name": "ANN"\n  }\n]', r.getValueAsString());
        List<Object> rows = (List<Object>) new DataWeaveScriptResource.api2Contacts()
            .execute(new Map<String, Object>{ 'records' => '[{"last":"Doe"}]' }).getValue();
        Assert.areEqual('Doe', ((Contact) rows[0]).LastName);
        Boolean failed = false;
        try { new DataWeaveScriptResource.api2Broken().execute(new Map<String, Object>()); }
        catch (DataWeaveScriptException e) { failed = true; }
        Assert.isTrue(failed);
    }

    @IsTest
    static void otherApis() {
        AppLauncher.AppMenu.setOrgSortOrder(new List<Id>{ UserInfo.getUserId() });
        AppLauncher.AppMenu.setUserSortOrder(new List<Id>());
        AppLauncher.AppMenu.setAppVisibility(UserInfo.getUserId(), true);
        RestRequest req = new RestRequest();
        req.remoteAddress = '10.0.0.1';
        req.resourcePath = '/x';
        req.addHeader('h', '1');
        req.addParameter('p', '2');
        Assert.areEqual('1', req.headers.get('h'));
        Assert.areEqual('2', req.params.get('p'));
        RestResponse res = new RestResponse();
        res.addHeader('h', '3');
        Assert.areEqual('3', res.headers.get('h'));
        HttpRequest http = new HttpRequest();
        http.setCompressed(true);
        Assert.isTrue(http.getCompressed());
        Assert.isNull(System.Network.getLoginUrl(null));
        Assert.isNotNull(System.Search.query('FIND \'zzz\' RETURNING Account(Id)'));
        Contact c = new Contact(LastName = 'L', Account = new Account(Name = 'A'));
        Assert.areEqual('A', (String) c.Account.get('Name'));
    }
}
