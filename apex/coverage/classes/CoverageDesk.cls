public class CoverageDesk {
    public static Account createAccount(String name) {
        Account record = new Account(Name = name);
        insert record;
        return record;
    }

    public static Invoice__c createInvoice(String status, Decimal amount) {
        Invoice__c invoice = new Invoice__c();
        invoice.Name = 'INV';
        invoice.Status__c = status;
        invoice.Amount__c = amount;
        insert invoice;
        return invoice;
    }

    public static String fetchBody() {
        HttpRequest request = new HttpRequest();
        request.setEndpoint('https://example.com/coverage');
        request.setMethod('GET');
        HttpResponse response = new Http().send(request);
        return response.getBody();
    }

    public static String digest(String value) {
        return EncodingUtil.convertToHex(Crypto.generateDigest('SHA-256', Blob.valueOf(value)));
    }
}
