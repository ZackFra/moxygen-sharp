@IsTest
private class ExceptionDeskTest {
    @IsTest
    static void acceptsNames() {
        Assert.areEqual('Acme', ExceptionDesk.requireName('Acme'), 'name');
    }

    @IsTest
    static void rejectsBlankNames() {
        Boolean thrown = false;
        try {
            ExceptionDesk.requireName(' ');
        } catch (ExceptionDesk.DeskException e) {
            thrown = true;
            Assert.areEqual('Name is required', e.getMessage(), 'message');
        }
        Assert.isTrue(thrown, 'thrown');
    }

    @IsTest
    static void parsesCounts() {
        Assert.areEqual(12, ExceptionDesk.parseCount('12'), 'parsed');
    }

    @IsTest
    static void rejectsBadCounts() {
        Boolean thrown = false;
        try {
            ExceptionDesk.parseCount('nope');
        } catch (Exception e) {
            thrown = true;
            Assert.areEqual('Count is invalid', e.getMessage(), 'rewritten');
        }
        Assert.isTrue(thrown, 'thrown');
    }

    @IsTest
    static void readsExceptionMessages() {
        Exception error = new ExceptionDesk.DeskException('boom');
        Assert.areEqual('boom', ExceptionDesk.messageOf(error), 'message');
    }

    @IsTest
    static void castsStrings() {
        Object value = 'hello';
        Assert.areEqual('hello', ExceptionDesk.castString(value), 'cast');
    }

    @IsTest
    static void failedCastsAreCatchable() {
        Boolean thrown = false;
        try {
            ExceptionDesk.castString(1);
        } catch (Exception e) {
            thrown = true;
            Assert.isTrue(e.getMessage().contains('Invalid conversion from runtime type Integer'), 'apex cast message');
        }
        Assert.isTrue(thrown, 'cast failed');
    }

    @IsTest
    static void messagesCanBeReplaced() {
        Exception error = new ExceptionDesk.DeskException();
        error.setMessage('updated');
        Assert.areEqual('updated', error.getMessage(), 'set message');
        Assert.areNotEqual(null, error.getMessage(), 'message present');
    }
}
