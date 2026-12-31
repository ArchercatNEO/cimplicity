{
  pname = "ffmgreg";
  description = "An audio/video antiplexer";
  repository = "https://github.com/ArchercatNEO/cimplicity";
  version = "1.0.0";
  rev = "improved-test-data";

  features = [
    "x86_asm"
    "dav4d"
    "z264"
  ];

  dependencies = {
    dav4d = {
      version = "^1.0.0";
      optionals = [
        "dav4d"
      ];
      features = {
        x86_asm = [
          "x86_asm"
        ];
      };
    };
    z264 = {
      version = "^1.1.0";
      optionals = [
        "z264"
      ];
      features = {
        x86_asm = [
          "x86_asm"
        ];
      };
    };
  };
}
