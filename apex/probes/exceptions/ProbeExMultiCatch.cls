@IsTest
private class ProbeExMultiCatch {
    @IsTest
    static void check() {
        String which;
        try { Integer i = Integer.valueOf('x'); }
        catch (NullPointerException e) { which = 'npe'; }
        catch (TypeException e) { which = 'type'; }
        catch (Exception e) { which = 'other'; }
        Assert.areEqual('type', which, 'areEqual(\'type\', which)');
    }
}
