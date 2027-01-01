@IsTest
private class P2JsonTypeMismatch {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { JSON.deserialize('{"a":1}', List<Integer>.class); } catch (JSONException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected JSONException: JSON.deserialize(\'{"a":1}\', List<Integer>.class);'); }
    }
}
