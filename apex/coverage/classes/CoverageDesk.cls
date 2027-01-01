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

    public static Decimal scaled(Decimal amount) {
        return amount.setScale(2, RoundingMode.HALF_UP);
    }

    public static String greeting() {
        return Label.CoverageGreeting;
    }

    public static String metadataFlag() {
        return CoverageMeta__mdt.getInstance('Default').Flag__c;
    }

    public static void publish(String message) {
        EventBus.publish(new CoverageEvent__e(Message__c = message));
    }

    public static Invoice__c upsertInvoice(String externalId, String status) {
        Invoice__c invoice = new Invoice__c();
        invoice.Name = 'INV';
        invoice.ExternalId__c = externalId;
        invoice.Status__c = status;
        upsert invoice ExternalId__c;
        return invoice;
    }

    public static String parsedName(String payload) {
        JSONParser parser = JSON.createParser(payload);
        while (parser.nextToken() != null) {
            if (parser.getCurrentToken() == JSONToken.FIELD_NAME && parser.getText() == 'name') {
                parser.nextToken();
                return parser.getText();
            }
        }
        return null;
    }
}
