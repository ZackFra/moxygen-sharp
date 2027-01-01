@IsTest
private class P2JsonTypeMismatch {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { JSON.deserialize('{"a":1}', List<Integer>.class); } catch (JSONException ex_) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected JSONException: JSON.deserialize(\'{"a":1}\', List<Integer>.class);'); }
    }
}
