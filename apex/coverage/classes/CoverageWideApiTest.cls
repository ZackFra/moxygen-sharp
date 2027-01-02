@IsTest
private class CoverageWideApiTest {
    class Handler implements Auth.RegistrationHandler {
        public User createUser(Id portalId, Auth.UserData data) { return new User(LastName = data.lastName, Email = data.email); }
        public void updateUser(Id userId, Id portalId, Auth.UserData data) {}
    }

    class Plugin extends Auth.AuthProviderPluginClass {
        public String getCustomMetadataType() { return 'Cfg__mdt'; }
        public PageReference initiate(Map<String, String> config, String state) { return new PageReference('/x'); }
        public Auth.AuthProviderTokenResponse handleCallback(Map<String, String> config, Auth.AuthProviderCallbackState cb) {
            return new Auth.AuthProviderTokenResponse('p', 'tok', 'sec', cb.queryParameters.get('state'));
        }
        public Auth.UserData getUserInfo(Map<String, String> config, Auth.AuthProviderTokenResponse r) { return sample(); }
        public override Auth.OAuthRefreshResult refresh(Map<String, String> config, String token) { return new Auth.OAuthRefreshResult('new', token); }
    }

    class PostCopy implements SandboxPostCopy {
        public String seen;
        public void runApexClass(SandboxContext context) { seen = context.sandboxName(); }
    }

    class MyException extends Exception { public override String getMessage() { return 'custom'; } }

    static Auth.UserData sample() {
        return new Auth.UserData('id1', 'Ada', 'Lovelace', 'Ada Lovelace', 'ada@example.com', null, 'ada', 'en_US', 'p', null, new Map<String, String>());
    }

    @IsTest
    static void authNamespace() {
        Auth.RegistrationHandler h = new Handler();
        Assert.areEqual('Lovelace', h.createUser(null, sample()).LastName);
        SObject u = new User(Username = 'u@example.com');
        Assert.areEqual('u@example.com', ((User) u).username);
        Assert.areEqual('Ada', sample().FirstName);
        Auth.AuthProviderPluginClass p = new Plugin();
        Map<String, String> cfg = new Map<String, String>();
        Assert.areEqual('Cfg__mdt', p.getCustomMetadataType());
        Auth.AuthProviderCallbackState cb = new Auth.AuthProviderCallbackState(null, null, new Map<String, String>{ 'state' => 's1' });
        Assert.areEqual('s1', p.handleCallback(cfg, cb).state);
        Assert.areEqual('new', p.refresh(cfg, 'r').accessToken);
        Assert.areEqual('ada', p.getUserInfo(cfg, null).username);
    }

    @IsTest
    static void sandboxAndPhotos() {
        PostCopy pc = new PostCopy();
        Test.testSandboxPostCopyScript(pc, UserInfo.getOrganizationId(), UserInfo.getOrganizationId(), 'dev1');
        Assert.areEqual('dev1', pc.seen);
        ConnectApi.BinaryInput input = new ConnectApi.BinaryInput(Blob.valueOf('x'), 'image/png', 'a.png');
        Assert.isNotNull(input);
    }

    @IsTest
    static void metadataLayouts() {
        Metadata.Layout layout = new Metadata.Layout();
        Metadata.LayoutSection section = new Metadata.LayoutSection();
        section.style = Metadata.LayoutSectionStyle.OneColumn;
        Metadata.LayoutItem item = new Metadata.LayoutItem();
        item.behavior = Metadata.UiBehavior.Required;
        layout.layoutSections.add(section);
        layout.quickActionList = new Metadata.QuickActionList();
        Assert.areEqual(Metadata.UiBehavior.Required, item.behavior);
        Assert.areEqual(0, layout.quickActionList.quickActionListItems.size());
        Metadata.CustomMetadataValue v = new Metadata.CustomMetadataValue();
        v.Value = 'x';
        v.Field = 'F__c';
        Assert.areEqual('F__c', v.field);
        Assert.areEqual('x', v.value);
        Metadata.DeployMessage msg = new Metadata.DeployMessage();
        msg.problemType = Metadata.DeployProblemType.Error;
        Assert.areEqual(Metadata.DeployProblemType.Error, msg.problemType);
    }

    @IsTest
    static void runtimeMembers() {
        Compression.ZipWriter w = new Compression.ZipWriter();
        w.addEntry('a.txt', Blob.valueOf('hello'));
        Compression.ZipReader r = new Compression.ZipReader(w.getArchive());
        Assert.areEqual('hello', r.getEntry('a.txt').getContent().toString());

        Schema.DescribeFieldResult f = Contact.AccountId.getDescribe();
        Assert.areEqual(Account.SObjectType, f.referenceTo[0]);
        Assert.areEqual('AccountId', f.name);
        Assert.areEqual('Account', Account.SObjectType.getDescribe().label);

        Continuation c = new Continuation(40);
        String label = c.addHttpRequest(new HttpRequest());
        Assert.areEqual(1, c.getRequests().size());
        HttpResponse res = new HttpResponse();
        res.setBody('ok');
        Test.setContinuationResponse(label, res);
        Assert.areEqual('ok', Continuation.getResponse(label).getBody());

        Assert.areEqual(2, Math.rint(2.5));
        Assert.areEqual(1, System.requestVersion().major());
        Assert.isNotNull(StatusCode.UNABLE_TO_LOCK_ROW);
    }
    @IsTest
    static void mathAndObjects() {
        Object o = 0.5;
        Decimal r = Math.asin((Decimal) o);
        Assert.isTrue(r > 0.5);
        Decimal d = 0;
        Assert.areEqual(0, Math.tanh(d));
        Decimal pi = Math.PI;
        Decimal euler = Math.E;
        Assert.isTrue(pi > 3.14 && euler > 2.7);
        Assert.isTrue(180.0 / Math.PI > 57);
        Datetime now = Datetime.now();
        Assert.areEqual(now.addHours(4), now.addHours(new Account(NumberOfEmployees = 4).NumberOfEmployees + 0));
        Account acc = new Account(Name = 'a', NumberOfEmployees = 4);
        Assert.areEqual(0, Math.mod(acc.NumberOfEmployees, 2));
        Exception e = new MyException();
        Assert.areEqual('custom', e.getMessage());
        Assert.areEqual('Account', Account.SObjectType.getDescribe().name);
        insert acc;
        Contact c = new Contact(LastName = 'b', AccountId = acc.Id);
        insert c;
        Contact q = [SELECT Account.Name FROM Contact WHERE Id = :c.Id];
        Assert.areEqual(q.Account.Name, ((SObject) q).getSObject(Contact.AccountId).get('Name'));
    }
}
