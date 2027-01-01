@IsTest
private class P2JsonMalformed {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { JSON.deserializeUntyped('{"a":'); } catch (JSONException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected JSONException: JSON.deserializeUntyped(\'{"a":\');'); }
        { Boolean thrownFlag = false; try { JSON.deserialize('[1,', List<Integer>.class); } catch (JSONException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected JSONException: JSON.deserialize(\'[1,\', List<Integer>.class);'); }
    }
}
