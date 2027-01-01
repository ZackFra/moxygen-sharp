@IsTest
private class CoverageKeywordMembersTest {
    class Config {
        public String event;
        public Integer fixed = 2;
        public Boolean checked { get; set; }
        public static Integer internal = 5;
        public Config(String event) { this.event = event; }
        public Config() { event = 'none'; }
        public String describe() { return event + ':' + fixed; }
        public Integer sealed() { return fixed * 2; }
        public Integer twice() { return sealed() + this.sealed(); }
        public static String delegate() { return 'd'; }
    }

    @IsTest
    static void keywordFieldsAndMethods() {
        Config c = new Config('e');
        Assert.areEqual('e', c.event);
        c.fixed = 3;
        c.checked = true;
        Assert.isTrue(c.checked);
        Assert.areEqual('e:3', c.describe());
        Assert.areEqual(6, c.sealed());
        Assert.areEqual(12, c.twice());
        Assert.areEqual('d', Config.delegate());
        Assert.areEqual(5, Config.internal);
        Assert.areEqual('none', new Config().event);
        String payload = JSON.serialize(c);
        Assert.isTrue(payload.contains('"event":"e"'), payload);
        Config back = (Config)JSON.deserialize(payload, Config.class);
        Assert.areEqual(3, back.fixed);
    }
}
