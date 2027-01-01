@IsTest
private class P2HttpResDoc {
    @IsTest
    static void check() {
        HttpResponse res = new HttpResponse();
        res.setBody('<r><c>v</c></r>');
        Assert.areEqual('v', res.getBodyDocument().getRootElement().getChildElement('c', null).getText(), '\'v\' ;; res.getBodyDocument().getRootElement().getChildElement(\'c\', null).getText()');
    }
}
