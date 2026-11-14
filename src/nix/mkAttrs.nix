{
  writeJSON,
}:
{
  root,
  configurations
}: writeJSON "attrs.json" {
    inherit root;
    system = "x86_64-linux";

    outputs = {
      "out" = "./artifacts";
      "obj" = "./artifacts/obj";
      "bin" = "./artifacts/bin";
    };
    
    packages = configurations;
}