public class ProbeSquare extends ProbeShape {
    Integer side;
    public ProbeSquare(Integer side) { this.side = side; }
    public override Integer area() { return side * side; }
}
