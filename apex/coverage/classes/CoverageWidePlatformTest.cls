@IsTest
private class CoverageWidePlatformTest {
    class SoapMock implements WebServiceMock {
        public void doInvoke(Object stub, Object request, Map<String, Object> response, String endpoint, String soapAction, String requestName, String responseNS, String responseName, String responseType) {
            response.put('response_x', endpoint + ':' + requestName + ':' + responseType);
        }
    }

    @IsTest
    static void systemAndSite() {
        Assert.areEqual(0, System.purgeOldAsyncJobs(Date.today()));
        Assert.areEqual(System.ApplicationReadWriteMode.DEFAULT, System.getApplicationReadWriteMode());
        Assert.isNotNull(System.resetPassword(UserInfo.getUserId(), false).getPassword());
        Assert.isTrue(Collator.getInstance().compare('a', 'b') < 0);
        Assert.isTrue(Site.isValidUsername('a@example.com'));
        Assert.isNotNull(Site.getBaseUrl());
        Assert.isNull(Site.login('a@example.com', 'pw', '/'));
        FeatureManagement.setPackageIntegerValue('Seats', 5);
        Assert.areEqual(5, FeatureManagement.checkPackageIntegerValue('Seats'));
        Assert.areEqual(0, Database.getDeleted('Account', Datetime.now().addDays(-1), Datetime.now()).getDeletedRecords().size());
        insert new Account(Name = 'upd');
        Assert.isTrue(Database.getUpdated('Account', Datetime.now().addDays(-1), Datetime.now().addDays(1)).getIds().size() > 0);
    }

    @IsTest
    static void soapMock() {
        Test.setMock(WebServiceMock.class, new SoapMock());
        Map<String, Object> response = new Map<String, Object>();
        WebServiceCallout.invoke(null, 'req', response, new List<String>{ 'ep', 'act', 'ns', 'Req', 'ns', 'Res', 'T' });
        Assert.areEqual('ep:Req:T', response.get('response_x'));
    }

    @IsTest
    static void jwt() {
        Auth.JWT token = new Auth.JWT();
        token.setIss('issuer');
        token.setSub('me');
        token.setAdditionalClaims(new Map<String, Object>{ 'k' => 'v' });
        String compact = new Auth.JWS(token, 'cert').getCompactSerialization();
        Auth.JWT parsed = Auth.JWTUtil.parseJWTFromStringWithoutValidation(compact);
        Assert.areEqual('issuer', parsed.getIss());
        Assert.areEqual('v', parsed.getAdditionalClaims().get('k'));
        Assert.areEqual('STANDARD', Auth.SessionManagement.getCurrentSession().get('SessionSecurityLevel'));
        Auth.AuthConfiguration cfg = new Auth.AuthConfiguration('https://x.example.com', '/');
        Assert.isTrue(cfg.getUsernamePasswordEnabled());
        Assert.isTrue(Auth.AuthConfiguration.getAuthProviderSsoUrl('', '/', 'Dev').contains('Dev'));
    }
}
