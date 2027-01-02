@IsTest
private class CoverageNamedCalloutTest {
    @IsTest
    static void namedCredentialResolvesAndUsesMock() {
        Test.setMock(HttpCalloutMock.class, new CoverageCalloutMock());
        Assert.areEqual(
            'callout:Billing/orders',
            CoverageNamedCallout.resolvedEndpoint(),
            'callout endpoint'
        );
        Assert.areEqual(
            'coverage:callout:Billing/orders',
            CoverageNamedCallout.fetchOrders(),
            'mock still handles named credential callout'
        );
    }
}
