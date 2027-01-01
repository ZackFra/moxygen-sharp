public class F implements HttpCalloutMock {
    public HttpResponse respond(HttpRequest r) { HttpResponse s = new HttpResponse(); s.setBody('mocked'); return s; }
    @future(callout=true) public static void go() {
        HttpRequest r = new HttpRequest(); r.setEndpoint('https://example.com'); r.setMethod('GET');
        Trk.add(new Http().send(r).getBody());
    }
}
