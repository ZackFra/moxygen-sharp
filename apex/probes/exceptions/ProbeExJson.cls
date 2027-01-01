@IsTest
private class ProbeExJson {
    @IsTest
    static void check() {
        Boolean hit = false;
        try { JSON.deserializeUntyped('{bad'); } catch (JSONException e) { hit = true; }
        Assert.isTrue(hit, 'isTrue(hit)');
    }
}
