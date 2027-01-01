@IsTest
private class ProbeJsonStrict {
    @IsTest
    static void check() {
        Boolean hit = false;
        try { JSON.deserializeStrict('{"unknown":1}', Dto.class); } catch (JSONException e) { hit = true; }
        Assert.isTrue(hit, 'isTrue(hit)');
    }

    class Dto { public String name; }
}
