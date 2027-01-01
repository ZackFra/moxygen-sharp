@RestResource(urlMapping='/coverage/*')
global class CoveragePlatformRest {
    @HttpGet
    global static String fetch() {
        return RestContext.request.params.get('q') + ':' + RestContext.request.headers.get('X-In');
    }

    @HttpPost
    global static void create() {
        RestContext.response.statusCode = 201;
        RestContext.response.addHeader('X-Out', 'yes');
    }
}
