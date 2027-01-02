@IsTest
private class CoverageWide17CTest {
    static String failure(String resource) {
        try { Test.loadData(CoverageApproval__c.SObjectType, resource); } catch (Exception e) { return e.getMessage(); }
        return null;
    }

    @IsTest static void dmlErrorsBecomeMessages() {
        try { insert new List<Contact>{ new Contact(), new Contact(LastName = 'a', Email = 'bad') }; }
        catch (Exception e) { ApexPages.addMessages(e); }
        List<ApexPages.Message> messages = ApexPages.getMessages();
        Assert.areEqual(2, messages.size());
        Assert.areEqual('Required fields are missing: [LastName]', messages[0].getSummary());
        Assert.areEqual('Last Name', messages[0].getComponentLabel());
        Assert.areEqual('Email: invalid email address: bad', messages[1].getSummary());
        Assert.areEqual('Email', messages[1].getComponentLabel());

        try { update new Contact(Id = '003000000000001'); } catch (Exception e) { ApexPages.addMessages(e); }
        Assert.areEqual('Data Not Available', ApexPages.getMessages()[2].getSummary());
        Assert.areEqual('', new ApexPages.Message(ApexPages.Severity.INFO, 's', '').getDetail());
        try { new ApexPages.Message(ApexPages.Severity.INFO, null); Assert.fail(); }
        catch (NullPointerException e) { Assert.areEqual('Argument 2 cannot be null', e.getMessage()); }
    }

    @IsTest static void pageReferencesAndCookies() {
        Assert.isTrue(ApexPages.currentPage().getRedirect());
        Assert.isTrue(new PageReference('/home/home.jsp').getRedirect());
        Assert.isFalse(new PageReference('/apex/Home').getRedirect());
        Assert.isTrue(Pattern.matches('/resource/\\d+/CoverageAccounts/a.txt', PageReference.forResource('CoverageAccounts', 'a.txt').getUrl()));
        try { PageReference.forResource('Missing17C'); Assert.fail(); }
        catch (InvalidParameterValueException e) { Assert.areEqual('Static Resource does not exist', e.getMessage()); }
        Assert.areEqual('System.Cookie[c=v;path=/;expires=-1;isSecure=false;isHttpOnly=false]', String.valueOf(new Cookie('c', 'v', null, -1, false)));
        try { new Cookie('c', 'v', '/', 5, true, 'Bad'); Assert.fail(); }
        catch (InvalidParameterValueException e) { Assert.isTrue(e.getMessage().startsWith('Invalid SameSite value "Bad"')); }
        try { Test.setCurrentPage(null); Assert.fail(); }
        catch (NullPointerException e) { Assert.areEqual('Null passed into Test.setCurrentPage()', e.getMessage()); }
    }

    @IsTest static void controllers() {
        try { new ApexPages.StandardController(null); Assert.fail(); }
        catch (NullPointerException e) { Assert.areEqual('Argument cannot be null', e.getMessage()); }
        Assert.isNull(new ApexPages.StandardController(new Contact()).save());
        Assert.areEqual('Last Name', ApexPages.getMessages()[0].getComponentLabel());

        Contact fresh = new Contact(LastName = 'Fresh');
        ApexPages.StandardSetController creator = new ApexPages.StandardSetController(new List<Contact>{ fresh });
        PageReference target = creator.save();
        Assert.areEqual('/' + String.valueOf(fresh.Id).left(15), target.getUrl());

        ApexPages.StandardSetController pager = new ApexPages.StandardSetController([SELECT LastName FROM Contact]);
        Assert.areEqual(pager.getListViewOptions()[0].getValue(), pager.getFilterId());
        pager.setFilterId('00B000000000001');
        Assert.areEqual('00B000000000001EAA', pager.getFilterId());
        pager.getRecords()[0].put('LastName', 'Edited');
        try { pager.setPageSize(5); Assert.fail(); }
        catch (VisualforceException e) { Assert.areEqual('Modified rows exist in the records collection!', e.getMessage()); }
        pager.save();
        pager.setPageSize(5);
        Assert.areEqual(5, pager.getPageSize());
    }

    @IsTest static void restAndVersion() {
        RestRequest req = new RestRequest();
        req.requestBody = Blob.valueOf('hi');
        Assert.areEqual('RestRequest:[headers={}, httpMethod=null, params={}, remoteAddress=null, requestBody=Blob[2], requestURI=null, resourcePath=null]', String.valueOf(req));
        RestResponse res = new RestResponse();
        Assert.areEqual('RestResponse:[headers={}, responseBody=null, statusCode=null]', String.valueOf(res));
        try { res.addHeader('Content-Length', '1'); Assert.fail(); }
        catch (InvalidHeaderException e) { Assert.areEqual('Header name "Content-Length" is not allowed.', e.getMessage()); }

        Assert.isTrue(new Version(1, 2) == new Version(1, 2));
        Assert.isTrue(new Set<Version>{ new Version(1, 2) }.contains(new Version(1, 2)));
        try { new Version(1, 2, -3); Assert.fail(); }
        catch (InvalidParameterValueException e) { Assert.areEqual('Patch number is null or out of range (>= 0)', e.getMessage()); }
    }

    @IsTest static void siteAndAuth() {
        Assert.areEqual('', Site.getBaseUrl());
        Assert.isNull(Site.getSiteType());
        Assert.isFalse(Site.forgotPassword('a@b.com'));
        Assert.areEqual('/site/SiteTemplate.apexp', Site.getTemplate().getUrl());
        Assert.isNull(Network.communitiesLanding());
        Assert.isNull(Network.forwardToAuthPage('/x'));
        try { Site.getExperienceId(); Assert.fail(); }
        catch (RequiredFeatureMissingException e) { Assert.areEqual('This method can be invoked only from within a community.', e.getMessage()); }

        Assert.areEqual(Auth.VerificationMethod.TOTP, Auth.VerificationMethod.values()[0]);
        Assert.areEqual('VerificationResult:[message=m, redirect=null, success=true]', String.valueOf(new Auth.VerificationResult(null, true, 'm')));
        Assert.areEqual('OAuthRefreshResult:[accessToken=a, error=null, refreshToken=r]', String.valueOf(new Auth.OAuthRefreshResult('a', 'r')));
        Assert.areEqual('https://login.salesforce.com/services/auth/sso/' + UserInfo.getOrganizationId() + '/dev?community=https%3A%2F%2Fx.com&startURL=%2Fs',
            Auth.AuthConfiguration.getAuthProviderSsoUrl('https://x.com', '/s', 'dev'));

        Auth.JWT jwt = new Auth.JWT();
        Assert.areEqual(30, jwt.getNbfClockSkew());
        Assert.isNull(jwt.getAdditionalClaims());
        Assert.isTrue(((Map<String, Object>) JSON.deserializeUntyped(jwt.toJSONString())).containsKey('jti'));
        Auth.JWT parsed = Auth.JWTUtil.parseJWTFromStringWithoutValidation('eyJhbGciOiJIUzI1NiJ9.eyJhdWQiOlsiYSIsImIiXSwiZXhwIjoyMDAwMDAwMDAwfQ.c2ln');
        Assert.areEqual('[a, b]', parsed.getAud());
        Assert.areEqual(Datetime.newInstance(2000000000000L), parsed.getAdditionalClaims().get('exp'));
        try { parsed.getValidityLength(); Assert.fail(); } catch (NoAccessException e) { Assert.isTrue(e.getMessage().contains('getValidityLength')); }
        try { Auth.JWTUtil.parseJWTFromStringWithoutValidation('bad'); Assert.fail(); }
        catch (Auth.JWTValidationException e) { Assert.isTrue(e.getMessage().contains('incomingJWT')); }

        Assert.areEqual('+44 2079460000', UserManagement.formatPhoneNumber('44', '(20) 7946-0000'));
        try { UserManagement.formatPhoneNumber(null, '555'); Assert.fail(); }
        catch (InvalidParameterValueException e) { Assert.areEqual('Provide a country code.', e.getMessage()); }
        try { UserManagement.initPasswordlessLogin(UserInfo.getUserId(), Auth.VerificationMethod.EMAIL); Assert.fail(); }
        catch (NoAccessException e) { Assert.areEqual('Invalid Apex Context', e.getMessage()); }
    }

    @IsTest static void approvals() {
        Approval.ProcessSubmitRequest req = new Approval.ProcessSubmitRequest();
        Assert.isNull(req.getSkipEntryCriteria());
        Assert.areEqual('Approval.ProcessSubmitRequest[getObjectId=null;getProcessDefinitionNameOrId=null;getSkipEntryCriteria=null;getSubmitterId=null;]', String.valueOf(req));
        Approval.ProcessResult failed = Approval.process(req, false);
        Assert.isNull(failed.getActorIds());
        Assert.areEqual('missing required field: [objectId]', failed.getErrors()[0].getMessage());
        Assert.areEqual('objectId', failed.getErrors()[0].getFields()[0]);
        try { Approval.isLocked(new Contact()); Assert.fail(); }
        catch (StringException e) { Assert.areEqual('Invalid id at index 0: null', e.getMessage()); }

        CoverageApproval__c rec = new CoverageApproval__c(Name = 'Rec', Kind__c = 'multi', Amount__c = 200, Stage__c = 'Draft', Note__c = 'note');
        insert rec;
        req.setObjectId(rec.Id);
        Approval.ProcessResult submitted = Approval.process(req);
        Approval.ProcessWorkitemRequest act = new Approval.ProcessWorkitemRequest();
        act.setWorkitemId(submitted.getNewWorkitemIds()[0]);
        act.setAction('reject');
        Assert.areEqual('Illegal transition type', Approval.process(act, false).getErrors()[0].getMessage());
        act.setAction('Reject');
        Approval.ProcessResult done = Approval.process(act);
        Assert.areEqual('Rejected', done.getInstanceStatus());
        Assert.isNull(done.getActorIds());
        Assert.isNull(done.getErrors());
    }

    @IsTest static void loadDataAndSearch() {
        CoverageApproval__c row = (CoverageApproval__c) Test.loadData(CoverageApproval__c.SObjectType, 'Wide17CGood')[0];
        Assert.areEqual('One', row.Name);
        Assert.areEqual(Date.newInstance(2020, 1, 2), row.Due__c);
        Assert.areEqual(Datetime.newInstanceGmt(2020, 1, 2, 8, 0, 0), row.CreatedDate);
        Assert.areEqual(UserInfo.getUserId(), row.CreatedById);
        Assert.areEqual('Unknown field: Bogus', failure('Wide17CUnknown'));
        Assert.areEqual('CSV Parse error: \'1/2/2020\' is not a valid value for the type xsd:date', failure('Wide17CDate'));
        Assert.areEqual('CSV Parse error: \'abc\' is not valid for the type xsd:double', failure('Wide17CNum'));
        Assert.areEqual('Static Resource has no content: Wide17CEmpty', failure('Wide17CEmpty'));
        Assert.areEqual('staticResourceName cannot be null', failure(null));

        Contact c = new Contact(LastName = 'Found');
        insert c;
        Test.setFixedSearchResults(new List<Id>{ c.Id, c.Id });
        Assert.areEqual(1, [FIND 'zz' RETURNING Contact(Id)][0].size());
    }

    @IsTest static void stripInaccessible() {
        List<Contact> source = new List<Contact>{ new Contact(LastName = 'a') };
        SObjectAccessDecision decision = Security.stripInaccessible(AccessType.READABLE, source);
        Assert.areEqual('SObjectAccessDecision:[modifiedIndexes={}, records=(Contact:{LastName=a}), removedFields={}]', String.valueOf(decision));
        decision.getRecords()[0].put('LastName', 'b');
        Assert.areEqual('a', source[0].LastName);

        Account a = new Account(Name = 'Parent');
        insert a;
        insert new Contact(LastName = 'c', AccountId = a.Id);
        decision = Security.stripInaccessible(AccessType.UPDATABLE, [SELECT LastName, Account.CreatedDate FROM Contact]);
        Assert.isTrue(decision.getRemovedFields().get('Account').contains('CreatedDate'));
        Assert.isTrue(decision.getModifiedIndexes().contains(0));
        decision = Security.stripInaccessible(AccessType.UPDATABLE, [SELECT Name, (SELECT CreatedDate FROM Contacts) FROM Account]);
        Assert.isTrue(decision.getRemovedFields().get('Contact').contains('CreatedDate'));
    }

    static User localized(String locale) {
        User u = new User(LastName = 'loc', Alias = 'loc', Email = 'loc@example.com', Username = locale + '.w17c@example.com',
            TimeZoneSidKey = 'GMT', LocaleSidKey = locale, EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
        insert u;
        return u;
    }

    @IsTest static void localeFormats() {
        Map<String, String> expected = new Map<String, String>{
            'de_DE' => '02.01.2020|02.01.2020, 15:04|02.01.2020, 15:04:05 GMT',
            'fr_FR' => '02/01/2020|02/01/2020 15:04|02/01/2020 15:04:05 UTC',
            'en_AU' => '2/1/2020|2/1/2020, 3:04 pm|2/1/2020, 3:04:05 pm GMT',
            'ja_JP' => '2020/01/02|2020/01/02 15:04|2020/01/02 15:04:05 GMT',
            'ko_KR' => '2020. 1. 2.|2020. 1. 2. PM 3:04|2020. 1. 2. PM 3시 4분 5초 GMT',
            'fr_CA' => '2020-01-02|2020-01-02 15 h 04|2020-01-02 15 h 04 min 05 s UTC'
        };
        Date d = Date.newInstance(2020, 1, 2);
        Datetime t = Datetime.newInstanceGmt(2020, 1, 2, 15, 4, 5);
        for (String locale : expected.keySet()) {
            System.runAs(localized(locale)) {
                Assert.areEqual(expected.get(locale), d.format() + '|' + t.format() + '|' + t.formatLong(), locale);
                Assert.areEqual(d, Date.parse(d.format()));
                Assert.areEqual(t.addSeconds(-5), Datetime.parse(t.format()));
            }
        }
        System.runAs(localized('en_ZA')) {
            Assert.areEqual('1\u00A0234,5', (1234.5).format());
        }
    }
}
