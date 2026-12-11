// Link against the upstream Unity HLSLcc library.
#include "hlslcc.h"
#include <fstream>
#include <iostream>

class Diagnostics : public HLSLccReflection
{
    void OnDiagnostics(const std::string& error, int line, bool isError) override
    {
        std::cerr << line << (isError ? ": error: " : ": ") << error << '\n';
    }
};

int main(int argc, char** argv)
{
    if (argc != 3)
        return 2;

    Diagnostics diagnostics;
    GLSLCrossDependencyData dependencies;
    HLSLccSamplerPrecisionInfo precision;
    GLSLShader result{};
    if (!TranslateHLSLFromFile(argv[1], 0, LANG_METAL, nullptr, &dependencies,
                               precision, diagnostics, &result) || result.sourceCode.empty())
        return 1;
    std::ofstream output(argv[2]);
    output << result.sourceCode;
    return output ? 0 : 1;
}
