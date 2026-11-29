{
  pname = "ffmgreg";
  description = "An audio/video antiplexer";
  repository = "https://ArchercatNEO/ffmgreg";
  version = "1.0.0";

  features = [
    "x86-asm"
    "dav1d"
    "x264"
  ];

  dependencies = {
    dav1d = {
      version = "^1.2.3";
      optionals = [
        "dav1d"
      ];
      features = {
        x86-asm = [
          "x86-asm"
        ];
      };
    };
    x264 = {
      version = "^3.1.4";
      optionals = [
        "x264"
      ];
      features = {
        x86-asm = [
          "x86-asm"
        ];
      };
    };
  };
}