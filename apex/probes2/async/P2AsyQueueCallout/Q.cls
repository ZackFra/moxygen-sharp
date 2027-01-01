public class Q implements Queueable, Database.AllowsCallouts, HttpCalloutMock {
    public HttpResponse respond(HttpRequest r) { HttpResponse s = new HttpResponse(); s.setStatusCode(201); return s; }
    public void execute(QueueableContext c) {
        HttpRequest r = new HttpRequest(); r.setEndpoint('https://example.com'); r.setMethod('POST');
        Trk.add(String.valueOf(new Http().send(r).getStatusCode()));
    }
}
