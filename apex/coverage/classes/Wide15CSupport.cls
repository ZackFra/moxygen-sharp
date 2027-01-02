public class Wide15CSupport implements EventBus.EventPublishSuccessCallback, WebServiceMock, HttpCalloutMock {
    public static List<String> seen = new List<String>();
    public static String mode = '';

    public static void reset(String next) { seen = new List<String>(); mode = next; }
    public static String log() { return String.join(seen, '|'); }

    public static void publish(String messages) {
        List<Wide15C__e> events = new List<Wide15C__e>();
        for (String m : messages.split(',')) events.add(new Wide15C__e(Message__c = m));
        EventBus.publish(events);
    }

    public static void handle(List<Wide15C__e> events) {
        EventBus.TriggerContext ctx = EventBus.TriggerContext.currentContext();
        String batch = '';
        for (Wide15C__e e : events) batch += e.Message__c;
        seen.add(batch + ctx.retries + (ctx.lastError == null ? '' : ':' + ctx.lastError));
        if (mode == 'map') seen.add(String.valueOf(Trigger.newMap.size()));
        if (mode == 'retry' && ctx.retries < 1) throw new EventBus.RetryableException('again');
        if (mode == 'resume') {
            ctx.setResumeCheckpoint(events[0].ReplayId);
            mode = '';
            throw new EventBus.RetryableException('ignored');
        }
        if (mode == 'chain') { mode = ''; publish('z'); }
    }

    public void onSuccess(EventBus.SuccessResult result) { seen.add(UserInfo.getUserType()); }

    public HttpResponse respond(HttpRequest request) {
        HttpResponse res = new HttpResponse();
        res.setBody('ok');
        return res;
    }

    public void doInvoke(Object stub, Object request, Map<String, Object> response, String endpoint, String soapAction,
            String requestName, String responseNS, String responseName, String responseType) {
        response.put('response_x', 'soap');
    }

    public static String call() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com');
        req.setMethod('GET');
        try { return new Http().send(req).getBody(); }
        catch (CalloutException e) { return 'refused'; }
    }

    public static String soap() {
        Map<String, Object> response = new Map<String, Object>();
        WebServiceCallout.invoke(new Wide15CSupport(), 'req', response,
            new String[]{ 'https://example.com', 'act', 'urn:x', 'go', 'urn:x', 'goResponse', 'String' });
        return (String) response.get('response_x');
    }

    public String finish() { return 'finished'; }
    public static void quiet() { seen.add('quiet'); }
}
