@RestResource(urlMapping='/svc/*')
global class Svc {
    @HttpPost global static void post() {
        insert (Account) JSON.deserialize(RestContext.request.requestBody.toString(), Account.class);
        RestContext.response.statusCode = 201;
        RestContext.response.responseBody = Blob.valueOf('ok');
    }
}
