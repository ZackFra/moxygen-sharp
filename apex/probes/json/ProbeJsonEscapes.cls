@IsTest
private class ProbeJsonEscapes {
    @IsTest
    static void check() {
        String s = 'q"uote\nline';
        Assert.isTrue(s.equals((String) JSON.deserialize(JSON.serialize(s), String.class)), 'isTrue(s.equals((String) JSON.deserialize(JSON.serialize(s), String.class)))');
    }
}
