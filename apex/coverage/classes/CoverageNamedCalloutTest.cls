@IsTest
private class CoverageNamedCalloutTest {
    @IsTest
    static void namedCredentialResolvesAndUsesMock() {
        Test.setMock(HttpCalloutMock.class, new CoverageCalloutMock());
        Assert.areEqual(
            'https://Billing.named-credential.local/orders',
            CoverageNamedCallout.resolvedEndpoint(),
            'callout endpoint'
        );
        Assert.areEqual(
            'coverage:https://Billing.named-credential.local/orders',
            CoverageNamedCallout.fetchOrders(),
            'mock still handles named credential callout'
        );
    }
}
