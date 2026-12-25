// Stands in for any shader of the game that has no replacement: plain picture, so it can be seen and reported.
Shader "Jazz/Missing"
{
    Properties { _MainTex ("Base", 2D) = "white" {} }
    SubShader { Pass { SetTexture [_MainTex] { combine texture } } }
}
