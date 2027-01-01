@RestResource(urlMapping='/svc/*')
global class Svc {
    @HttpGet global static String get() { RestRequest r = RestContext.request; return r.requestURI.substringAfterLast('/') + ':' + r.params.get('q'); }
}
