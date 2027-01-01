@IsTest
private class P2LibUrlOrg {
    @IsTest
    static void check() {
        Assert.isNotNull(Url.getOrgDomainUrl(), 'Url.getOrgDomainUrl()');
        Assert.areEqual('https', Url.getOrgDomainUrl().getProtocol(), '\'https\' ;; Url.getOrgDomainUrl().getProtocol()');
    }
}
