public class CoverageNamedCallout {
    public static String resolvedEndpoint() {
        HttpRequest request = new HttpRequest();
        request.setEndpoint('callout:Billing/orders');
        return request.getEndpoint();
    }

    public static String fetchOrders() {
        HttpRequest request = new HttpRequest();
        request.setEndpoint('callout:Billing/orders');
        request.setMethod('GET');
        HttpResponse response = new Http().send(request);
        return response.getBody();
    }
}
