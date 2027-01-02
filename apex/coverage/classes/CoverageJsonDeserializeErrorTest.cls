@IsTest
private class CoverageJsonDeserializeErrorTest {
    public class JsonErrorOrder {
        public String title;

        public JsonErrorOrder() {
        }
    }

    @IsTest
    static void deserializeUntypedRejectsInvalidJson() {
        assertUntypedThrows('{', 'truncated object');
        assertUntypedThrows('{"label":"Summer"', 'unterminated object');
        assertUntypedThrows('not-json', 'bare word');
        assertUntypedThrows('{"label":}', 'missing value');
        assertUntypedThrows('', 'empty input');
        assertUntypedThrows('{"label":"Summer",}', 'trailing comma');
        // The org parser reads the first value and ignores trailing text.
        Assert.areEqual('Summer', ((Map<String, Object>) JSON.deserializeUntyped('{"label":"Summer"} extra')).get('label'));
        assertUntypedThrows(null, 'null input');
    }

    static void assertNullInput(Boolean strict) {
        String msg;
        try {
            if (strict) JSON.deserializeStrict(null, Account.class);
            else JSON.deserialize(null, Account.class);
        } catch (NullPointerException e) { msg = e.getMessage(); }
        Assert.areEqual('Argument cannot be null.', msg);
    }

    @IsTest
    static void deserializeRejectsInvalidJson() {
        assertDeserializeThrows('{', 'truncated object');
        assertDeserializeThrows('{"title":"Spring"', 'unterminated object');
        assertDeserializeThrows('not-json', 'bare word');
        assertDeserializeThrows('{"title":}', 'missing value');
        assertDeserializeThrows('', 'empty input');
        assertDeserializeThrows('{"title":"Spring",}', 'trailing comma');
        Assert.areEqual('Spring', ((JsonErrorOrder) JSON.deserialize('{"title":"Spring"} extra', JsonErrorOrder.class)).title);
        assertNullInput(false);
    }

    @IsTest
    static void deserializeStrictRejectsInvalidJson() {
        assertStrictThrows('{', 'truncated object');
        assertStrictThrows('{"title":"Spring"', 'unterminated object');
        assertStrictThrows('not-json', 'bare word');
        assertStrictThrows('{"title":}', 'missing value');
        assertStrictThrows('', 'empty input');
        assertStrictThrows('{"title":"Spring",}', 'trailing comma');
        Assert.areEqual('Spring', ((JsonErrorOrder) JSON.deserializeStrict('{"title":"Spring"} extra', JsonErrorOrder.class)).title);
        assertNullInput(true);
    }

    @IsTest
    static void deserializeStillReadsValidJson() {
        Map<String, Object> untyped = (Map<String, Object>) JSON.deserializeUntyped('{"title":"Spring"}');
        Assert.areEqual('Spring', (String) untyped.get('title'), 'valid untyped object');

        JsonErrorOrder restored = (JsonErrorOrder) JSON.deserialize('{"title":"Spring"}', JsonErrorOrder.class);
        Assert.areEqual('Spring', restored.title, 'valid typed object');

        JsonErrorOrder strict = (JsonErrorOrder) JSON.deserializeStrict('{"title":"Spring"}', JsonErrorOrder.class);
        Assert.areEqual('Spring', strict.title, 'valid strict object');
    }

    static void assertUntypedThrows(String payload, String reason) {
        Boolean thrown = false;
        try {
            JSON.deserializeUntyped(payload);
        } catch (JSONException error) {
            thrown = true;
            Assert.isTrue(error.getMessage() != null, 'deserializeUntyped JSONException has a message for ' + reason);
        }
        Assert.isTrue(thrown, 'deserializeUntyped throws JSONException for ' + reason);
    }

    static void assertDeserializeThrows(String payload, String reason) {
        Boolean thrown = false;
        try {
            JSON.deserialize(payload, JsonErrorOrder.class);
        } catch (JSONException error) {
            thrown = true;
            Assert.isTrue(error.getMessage() != null, 'deserialize JSONException has a message for ' + reason);
        }
        Assert.isTrue(thrown, 'deserialize throws JSONException for ' + reason);
    }

    static void assertStrictThrows(String payload, String reason) {
        Boolean thrown = false;
        try {
            JSON.deserializeStrict(payload, JsonErrorOrder.class);
        } catch (JSONException error) {
            thrown = true;
            Assert.isTrue(error.getMessage() != null, 'deserializeStrict JSONException has a message for ' + reason);
        }
        Assert.isTrue(thrown, 'deserializeStrict throws JSONException for ' + reason);
    }
}
