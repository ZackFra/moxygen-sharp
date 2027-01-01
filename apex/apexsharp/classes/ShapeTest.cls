@IsTest
private class ShapeTest {
    @IsTest
    static void baseAreaIsZero() {
        Shape shape = new Shape('plain');
        Assert.areEqual(0, shape.area(), 'base area');
    }

    @IsTest
    static void circleAreaUsesRadius() {
        Circle circle = new Circle(2);
        Assert.areEqual(12, circle.area(), '2 * 2 * 3');
    }

    @IsTest
    static void rectangleAreaUsesSides() {
        Rectangle rectangle = new Rectangle(3, 4);
        Assert.areEqual(12, rectangle.area(), '3 * 4');
    }

    @IsTest
    static void virtualDescribeUsesRuntimeType() {
        Shape shape = new Circle(2);
        Assert.areEqual('circle:12', shape.describe(), 'circle describe');
    }

    @IsTest
    static void rectangleOverridesDescribe() {
        Shape shape = new Rectangle(3, 4);
        Assert.isTrue(shape.describe().contains('3'), 'width in describe');
        Assert.areNotEqual('rectangle:12', shape.describe(), 'override adds sides');
    }

    @IsTest
    static void storesNameFromConstructor() {
        Assert.areEqual('circle', new Circle(1).name, 'circle name');
        Assert.areEqual('rectangle', new Rectangle(1, 1).name, 'rectangle name');
    }

    @IsTest
    static void collectsMixedShapes() {
        List<Shape> shapes = new List<Shape>{ new Circle(2), new Rectangle(3, 4) };
        Decimal total = 0;
        for (Shape shape : shapes) {
            total += shape.area();
        }
        Assert.areEqual(24, total, 'combined area');
    }

    @IsTest
    static void comparesShapeAreas() {
        Assert.areEqual(new Circle(2).area(), new Rectangle(3, 4).area(), 'same area');
        Assert.areNotEqual(new Circle(1).area(), new Circle(2).area(), 'different area');
    }

    @IsTest
    static void keepsInstanceState() {
        Circle circle = new Circle(5);
        Assert.areEqual(5, circle.radius, 'radius');
        circle.radius = 1;
        Assert.areEqual(3, circle.area(), 'updated radius');
    }

    @IsTest
    static void describesBaseShape() {
        Assert.areEqual('plain:0', new Shape('plain').describe(), 'base describe');
    }
}
