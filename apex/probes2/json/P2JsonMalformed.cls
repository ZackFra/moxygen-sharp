@IsTest
private class P2JsonMalformed {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { JSON.deserializeUntyped('{"a":'); } catch (JSONException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected JSONException: JSON.deserializeUntyped(\'{"a":\');'); }
        { Boolean thrown_ = false; try { JSON.deserialize('[1,', List<Integer>.class); } catch (JSONException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected JSONException: JSON.deserialize(\'[1,\', List<Integer>.class);'); }
    }
}
