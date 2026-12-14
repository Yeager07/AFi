using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class ProductRowParityTests
{
    // Решения Python используются только как ожидаемые результаты; выполняется настоящий C#-парсер.
    // Текст вызовов и строк проверяется агрегированным SHA-256; приватных строк нет.
    private static readonly (string Rows,string Answers,string Calls)[] Expected =
    [
        ("a467c20d1ce99ee9c1235e33b2def5264628f86c05a0dd4f08686fec8af500fa","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("5a395a121c6b684c639881460e604fd1a7de53470e373a13d94f0dcab450b822","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("0bc37570c87601920e9965ce827be3054405a842b7fbe09f1ad5c48b627be232","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("c69c2ce0d0208866daa028b226a890c16ae50c7a9294b0307cab82d22e59d90b","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("629697881b107f45943b590553644c30ee553ace21fc00691e33bebf7f522d30","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("997c2124fa4b6ff1f071750c93de9005c6aad03fc062f224231e419ef4005639","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("81313675354d5f21b235e5b8710088759f0575d61e9738885daee6e4c6bb7673","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("e075415e4801cd5cec3b6a39954d0cb4650120dadc43db0cc702fe1e502019f8","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("451f9970160f50a57fa13a80753b00e5f74c50beccda8d452b7ec99900f3fa86","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("fe049d594bc2c454ef9f466af465f0f69896d0a63fb5aa02ae1613b85cd16b6a","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("1a025ea6e807266f0a77dde5c6efafb30a2cdc0660b2892964977fb4e8e472f5","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("5089d1cf3bb3e15d52d380331e96efe555357f0b72398d89303459b80427e2de","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("3df1893ff212635ac26274819aeb9189bdfc34e992dcf192c149b54cd2495ed4","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("104f4f1578366d4f9f6c1d86e55f571bbfb2851948da3479c477afcd5a2f4bce","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("f415418a5da0c9fe137aab117d66514ad73016649ba75d93b3c7e78aafd6c29b","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("97e5a70efe7df05d09915a78eec8cb47b92b2558cda84973db7ebaca1656e3c6","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("375980d8937add634f93206e4f93002577b7ce1a73a8abf40ded6cdb8633ff41","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("9d715be9118e1455b9cbac90a4b6b6a4f10b27e320120239c5179f03aa315fae","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("492c33f14f3a6018c882b3ca7b9ac2896ab527ea7dda833969d83b32415510d2","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("f33df4ceae9c79f4e85fe58698c8235b0e9cb7ee4fba7f8ce5e692c0e58e7cd5","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("1cbf689bb64ae9e6141145c2fd1f794e68ffc6adf0f909d8be7dfacc0a3072e3","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("33ff34ba1f4db2428da66a9fbfc5faabdc02fde94cb417ea03ed2a175297ab89","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("f41845b2777fddc38fd0a7bf5ba62c78e46c1bb69059b9a14e7e8a32af51fedc","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("be56d9b78cb720f9f85df25ea011590783290b145eecbf82d5a0cf22c726fb7c","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("a13feac4ef8930d0696d0bcd1ef58d49e40e9263446344adfdd5290f5f5cc227","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("0884f775a0fc8da9471de93090bc852b0290712241bdcf89c33c5931bf7e0783","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("45ee3fee4d40029cec6dfb1db9b6801851b364197336b3bde657a871207964c3","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("174ca5cedbe8df6cc875c8bc39743a1c6ac9c252b8560da0aeb856188833dac8","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("6d3387fd6e39902f1437768eccf059bc89c02074a5e48da8b04a4c3e93c6c282","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("f4191717daf1c4d00b446f57a56c5cd9c3e923d654f75e0e525608271866c24c","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("ba8e065c4a0be06cb2a4f25fcd07f50ea52dbb41a390b08f5c19517567902f2e","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("c3d8f104460c7a20187cd2c819cd5fbeec3f7a5e7fbc3175dcdca59262d9c6c3","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("616f5864d84b2f6f75c5745b8b2c45a8cb976bb80dcf9879b91eae8311a45d01","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("03e89c08bc2bb882b1fb96f10ed41f00a72cafe1e771b4501001ac21533b2014","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("b98a0d7cc083b11dd0bbc862330c8217902f9c425634fe90b2b68dc56c016e57","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("195e7283f8e9cf9b85b3b7f0cecff265e0841d68456b998cf5d57667afe92459","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("60e68c85147df213c39b6306064d4bee16a649be0c24de9ad19969f3dfe11df1","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("0cee1b49d4303ec8956f05388b1933a476651fb568db2ed4e0dd5c26cecddd64","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("c6e01e2ac45acac5b3ff200b49025e0170c655cbbfffaca92778c1d69c00d84f","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("f8fae3029708f313623296b552580fa8524553574838c29c2ef9adc24cff90a4","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("e93a90b3927f7094334f6f55240212ff1ab0d674190c1f68692f1e59200661af","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("c3d1db30caf5f260d571471cd9a2859164f1bdea2d3044dee2eb7f9cc8cbcc7d","1111111","b9d72d03a0cc79b27eef91319219db3e06c3538e06dddc2bc76586e9a59e7153"),
        ("16ce932a58b2ed4ae035dc66f460dd37ef962b943ab656e7baa70574ad97cc0c","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("84ca0da75b573abc2f47db9bf3859448d34667aba5e3173c71c137e343bcee1d","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("1115d529c659f317f5bbe344829fd4f4cbc2348fc89972b790cd0fa0bd430726","11111","e2006fde3014ee1860b2507bfcb4489acafef94388b4dd44516eb2ef1c7eeff9"),
        ("e22c281a4177ba95079bca3f79b6ca6f0b3b18ec80ac384b4373234e3e6ebe52","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("7716222fd46b8e50527bcf4bcd6dbfb8db5c2793b1f5a5f2a58c79de5ce13b80","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("974106be617aa29cb9f8e80c3a5e587fc3ded64f18e14a17b937a5904f3bea3e","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("dc07879cdc973f0f70916ed551f5f40076326bc3cb95191fdb64af0a3f715152","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("4f06bb4231e925fc7b28ae05a7707e8283d9dc9f406ab38dcf543766faa9a425","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("a17153048dda1e8ee124005f9bd624272b5b06d20b1f004ba6c88b2082769b86","1111111","d6743666e2f2c2a56cf971edabd4e4ca95427cf0d03b98859bdea8be4e656c8a"),
        ("cde5d199fca40898b04ef57552d5c763a7728f441eb18b876956e2e7c0445758","111111","cbf6f1acb114a9161ab82cefb729733f463aa1898367c3b5d42cfb3121ed3403"),
        ("ae02d6d285afecaaacaaa0f25586a7a395c2f933ce8006824fca586cee53e264","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("34fdb02f07a81a9d08dbc482d4f7d1fc13ae4f6e9ee3a2ee17ead215ee64b27d","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("869d3fc19644f66a527dd9543dde97512d0e13d49d9437f1f287b308a87f9293","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("ef5018eb969fda79c5f39f340a69b1889efc72ca88d06b2063ad320b303865a6","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("3ba550d9d26cd533567ef9ff3520a2214e83fa27ddf1413afad9e2b94ca807fc","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("efe6010d43d850e77accba975b0cd89f310b0d853d6a25fb6a6268d7cf89de88","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("9f7aa71c8c3137e790996ce48551060a797da02f7ccf2886cc902b35b7bc0822","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("020173a1bd1f1a9c946c0cdac5b213259219564cd6dfda78ac4e18f56c8fd6d4","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("a331d3a1d6f7ed9d9e68b4d941455805d69df74a03d510f5bd915c2f4b74a8d8","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("63a3484fd67a003f9723fda42dbff190732b006f3e0a92408a0f9aee4467f142","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("34fdb02f07a81a9d08dbc482d4f7d1fc13ae4f6e9ee3a2ee17ead215ee64b27d","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("ddfaf5718048e8e30e925559983060fb62ae0e8acf5eb5bc8a027121f5dc700a","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("7c218f71e9082d29ab6df019b353bfb716534b8363637446ff5e88b49834e29d","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("4615e064df445f660501e93ef6acde3b99b2612da313435e2207ed80795cd9d4","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("b14f21a125b61b42e20976d74235c11524986d5a6250f77fa292530adc31d721","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("b14f21a125b61b42e20976d74235c11524986d5a6250f77fa292530adc31d721","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("a3759f10e4f5ede7424767625dcc110867584e6a0b1f348935e1fce32a8dbeb3","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("78dfc1d6cf83bf2670c85978ed354efaa4726f8fa3206c36f9ecec40ffaa5f08","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("617d28bcfbe7859defa686077dbd519c728b315f3c815f73caa871adbd8ba6ff","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("b7940a2cc5a660dff477bccf8e82c3f34dde25de7fe56dbbf779ed951c7b89bf","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
        ("be7372f320e854d116eae8e86fcd52e683f4b17d2d1bb5baf9e9e6948bb944dc","","e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),
    ];
    private static readonly (string Calls,string Items,int Count)[] ProductExpected =
    [
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","757aceaff85481c06e30f5fd634bc4312c1b6d96dacfc43baf29f88b30799aac",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","12597b3b7b757fa06700dee45ad38e4b166b5058b3903ffc278c039162c0162d",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","540ac04ce845b719ba34ef97853175f5179fbd64ea909abc3dfaf522cac2b05b",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","6785bf166ffaa7eca68390ad6a1c1f94a89867d2c51cc8e5db11ff01e79f9a12",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","b3158931e36f29297b5e8cc57cc80081f627984e64da701946c9ce10630ac70e",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","8d964a13a3014fcdd8ec1b8ce8fccb9cf114cb8383ae74a0aad85389b5800307",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","e887fd65fb643c6715464ebbaf6992df8083d903c5975014e1fe8d7b4665f9bf",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","17c42b65fc3a34f76fe5e0547d3e43862c6492fbeaefa6d59b4649e647f78419",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","f75332d05fc3de52e4ca0295b78799277b48e537c4a1cd26584a991df7eb7a58",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","3f46e05560c5b4333102b39bfab8df2b7cfc409fc74dd6c57b327cd2665e9d4f",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","9516d15a01359ac626a759b09119e53209e6e878a99da1d485c2187ed346e1e5",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","eca46b6cfc10036d7136b26d24571d68c7c8808691cc96e7f716213be4f59200",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","ae55408ba2ee553e08e7aaba853c3cfd00eb8297fd9f0f5c37ea4501b2c104f6",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","69300e98d4f85c0ba9fa44fde1c01a02868779d434551173f1799b8465c6a89b",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","b5d7dc32c0dc6588e7a9a37e7091b91bab7996106b28b721497ff6dbcb6ce360",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","7226c2084f1a8eb1b2075c6f60a94badb74beed078ab6b6a3d853f4296d081a0",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","61aad37aa812958bc208cf7f46bb010ecd91b083fc069e56c904207f9b1ae619",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","5886142d9129faf8d36d914613d784b72902f0c338f3fa791412b9781055d96a",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","70e35cd9dced4589bfc800f3f6c17b5226465be97520f750f0962794b3a11fe0",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","6a8c373a71d86e0d0fcd50caa9b0daa21b43ae3345554710f2d7be81a877f344",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","2106144f5898f1c8d65a8f047a82a8ecc56b018a88026b1597ae7955e7c93728",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","ad440e0aa289a5c688af0a4f64893e2e1ce1e69576c2079d9e9033e724e8d9ee",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","b839592e9728687e2b81214987aa5dd4c51bcc5352a401298510e9c9689d7e6c",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","0023e3c6758cd9783cb6dbb7bd49e2b29b55d297d197702b8b57f4f3a2549194",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","cd00e292c5970d3c5e2f0ffa5171e555bc46bfc4faddfb4a418b6840b86e79a3",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","2e6155aca20adc15c26a6bad0f0115f2646f8a2d8875783b267ee195eb066725",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","1ed48201ad8f87d3e2eaa32a5d5cda90fa26f8063b0fc89fb443b764045bf0df",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","3eb4e9ad68d5848241c28a8d76ba7e410165943cc7883b7945c33575df1f6d28",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","29ed45a1a0d9a48fda8a3062b33fe1e9e752a17a18b09a530627906fdc6f0eb7",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","1b30d9c929b9fc71ab9785021b9d4aa9a3f1b561eb96a4b197ae23dc3cb859c5",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","1a52b3a2f1b7af8f47c79f2ebdae7fe726445dbd17dad40ba35d04122c722548",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","f63d9ec73b7aa2374bbb4df6aa2508981b08f5180828118fde3407300d091933",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","69e8be5c8512202a6efd91bd78ed3052525b6ba732e0b93e2afa7a506a82a0fc",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","3455147ff09e985845b4f5b4fcf89d2d4312bed50c114ce1c99295962e07e88b",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","183534abc2dd5c7e133099d6589f96ee804493a7810aff9e27ce1e4156f6f6d0",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","367c5599302723d2d816b4aae76ca89898379b26d65dd8a44cd3d8e5d2a86e7c",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","40b163ef1c3170af171c7b4f40711e88f72751fdeeb753ddf6004e07432de4bb",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","8b8e3485bcc3c1015db6d66cae0c342bcfacc35906f44fb612aa5f7f90891a61",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","1facda7e02730d6326fe5ca3bf33c881b234ffc7f4531382a070edda99eccbc4",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","b97975be9cdca2b32846ca1bc1863ee251015147a43087a322bd55d246ac0d08",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","d2258d870b469d3142c5651f4b8bccf63e85b675415246972da99acaa59c7642",0),
        ("5d44c8765a4c08398a60aefc8dbd6225a52281309756d5354200636ace37d42b","34c63478dfa450cb1b8d04e27c356d7962c0bdae835bcf0076f37a109ce34b23",7),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","8e88c58f34dd957439647417173a58f59030297b5432b8cfbaaa2e359bae15f1",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","d3a9a0baed427595dad685314b3e5f812980a882c496ccc5c9b1208180eba743",0),
        ("70eed6dd46398acfaba8e26f9f82b5c198aa6a3214c46f8fc70f3f996ed7c3a6","bc032f3a61d643428fbf0a4aaeb003aec1b56bb121e97c577578fd1c392f4835",5),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","bcd50a4936a80feca4207ff6b8d384be1281e0f275053f3166d2b11b38ecb6fb",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","d733ce8f4815e8fcc82ebfd284fa13b3949f17ad391644bc7859ebea7ecb4aa8",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","acf545f33df9498f8a5a5ac8ad68fa3a9d975e32896f792cdc370459cd8d680b",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","b10aeb0d6f7c9d2a2b4d9c0c1eb0626a37c0851dadc7fc9a3372a4e72aac04a7",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","71248b7d5848f4cf315ffce64a8d80849d5a0101c9875a6e13f56a006822128c",0),
        ("e34e010e6684c5e6619de523aa35afd840ce89e664e16fee665b62bade453bba","0829cbd62949e2fc9d780bd62b290c30695b7fc96f5056d406a5420881895055",7),
        ("3ee103705d6684bc6e68cf2bbbd580a7c0ce04286b5a3cf7f597ee8a41192902","471624c75e7be4756218298731ba760d0f02380eb382d98f4fb429cb0acc5b7e",6),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","ed5d3bbb77861034a4f28d72ed0beca291e77044973fd380d59cd57165a7f8c5",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","2b9de0d25d5510e2f502a38f3ef69f4421d66da6c2eeafb6540d355ff3c30430",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","7bdf2723d8ae94e0fbb3dd9b9e5229e8977ef9796aa266df94cf007b72c6df03",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","fb437344884fa5b446f17f61b2a48b54046b28325a0e68261e5ebf4a550c11a6",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","cc0ad2f5d26ab4d189a7db80cc9050f2e39758249cf2efbc6bf03afdd535612d",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","911e299e97b67041896f94cdded0bec0b1d2df9b1d128f6a222225928629836d",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","9bb0baec60ebab13c5c89815f07aee2c3eda622625557968bbd06ffd679d9f7d",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","6413b060e53fc942028720e23d3fda0e63bb80f6225784812b172efa42156824",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","0470e506efc4bd680db34591a2eed87ed21c0fb993b8468ce2cf92a462c4de3c",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","ac12bd4f61ac2b37cf21a10eab52bf1d39f53623aebfe87e9895fb26bddcf550",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","2b9de0d25d5510e2f502a38f3ef69f4421d66da6c2eeafb6540d355ff3c30430",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","99d51a8ee96ea18a8db39a962f10df948b30650aac483c1109bf37e4597d8932",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","d733ce8f4815e8fcc82ebfd284fa13b3949f17ad391644bc7859ebea7ecb4aa8",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","32e2b14a9755a1018ae78647decedad9b76a9c6ab0f838736202d9cd100c68d9",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","62b14867e4e79d50673d2f7474335229f54c478f56d2a910235e1953c6d29206",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","62b14867e4e79d50673d2f7474335229f54c478f56d2a910235e1953c6d29206",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","6f826dddc7ec6756e39e57fbbb7a5faebe8f142d02c13bf58b2f3eef7fcee0f3",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","1e1829b640b98531949334502d340038bfeebee11b88f976330a8a61a4b701d2",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","9326bf6e8e73bc48621bf813e140514b82cad1b20876896a8e186dffc3df419e",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","b5d7dc32c0dc6588e7a9a37e7091b91bab7996106b28b721497ff6dbcb6ce360",0),
        ("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","7226c2084f1a8eb1b2075c6f60a94badb74beed078ab6b6a3d853f4296d081a0",0),
    ];
    [Fact]
    public void PrefixMatchesFrozenPythonWithRealProductParser()
    {
        var root=FindFixtureRoot(); var bytes=File.ReadAllBytes(Path.Combine(root,"manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213",Hex(SHA256.HashData(bytes)));
        using var manifest=JsonDocument.Parse(bytes); var entries=manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73,entries.GetArrayLength()); Assert.Equal(73,Expected.Length);
        int total=0,rowCount=0,kept=0,calls=0,accepted=0,found=0;
        for(int i=0;i<entries.GetArrayLength();i++)
        {
            var entry=entries[i]; var path=entry.GetProperty("path").GetString()!;
            Assert.False(path.Contains("..")||path.Contains('\\')||Path.IsPathRooted(path));
            bytes=File.ReadAllBytes(Path.Combine(root,path)); Assert.Equal(entry.GetProperty("sha256").GetString(),Hex(SHA256.HashData(bytes)));
            using var doc=JsonDocument.Parse(bytes); var raw=doc.RootElement.GetProperty("input").GetProperty("blocks"); total+=raw.GetArrayLength();
            var blocks=new List<OcrBlock>(); foreach(var b in raw.EnumerateArray()) if(OcrBlockDecoder.TryDecode(b,out var decoded)) blocks.Add(decoded!);
            var expected=Expected[i]; int cursor=0; using var callHash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using var productCalls=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            ReceiptItem? Parse(string s)
            {
                AddText(callHash,s); Assert.True(cursor<expected.Answers.Length,$"Unexpected parser call #{i+1}.");
                calls++; var result=ProductRowParser.ParseProductRow(s);
                AddText(productCalls,s);AddItem(productCalls,result);
                bool valid=result is not null&&result.Name!="Товар"&&result.Price>0&&Math.Abs(result.Quantity*result.Price-result.Total)<=.01;
                Assert.Equal(expected.Answers[cursor++]=='1',valid);if(valid)accepted++;return result;
            }
            var rows=RowPreparationPipeline.PreparePrefix(blocks,Parse);
            Assert.Equal(expected.Answers.Length,cursor); Assert.Equal(expected.Calls,Hex(callHash.GetHashAndReset()));
            Assert.Equal(ProductExpected[i].Count,cursor);Assert.Equal(ProductExpected[i].Calls,Hex(productCalls.GetHashAndReset()));
            using var products=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach(var row in rows){var item=ProductRowParser.ParseProductRow(string.Join(" ",row.Blocks.Select(b=>b.Text)));if(item is not null)found++;AddItem(products,item);}
            Assert.Equal(ProductExpected[i].Items,Hex(products.GetHashAndReset()));
            rowCount+=rows.Count; using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256); AddInt(hash,rows.Count);
            foreach(var r in rows)
            {
                AddInt(hash,r.Blocks.Count); kept+=r.Blocks.Count;
                foreach(var b in r.Blocks)
                {
                    AddText(hash,b.Text);AddDouble(hash,b.Confidence);
                    foreach(var q in b.BoundingBox){AddDouble(hash,q.X);AddDouble(hash,q.Y);}
                    AddDouble(hash,MergedRowSplitter.X(b));AddInt(hash,b.HeaderRecovered?1:0);AddInt(hash,b.MarkerRecovered?1:0);
                    AddText(hash,b.TextRaw??"");AddInt(hash,b.ConfirmedTotal.HasValue?1:0);if(b.ConfirmedTotal.HasValue)AddDouble(hash,b.ConfirmedTotal.Value);
                }
            }
            Assert.True(expected.Rows==Hex(hash.GetHashAndReset()),$"Prefix mismatch #{i+1}.");
        }
        Assert.Equal(5620,total);Assert.Equal(2426,rowCount);Assert.Equal(4960,kept);Assert.Equal(25,calls);Assert.Equal(25,accepted);Assert.Equal(511,found);
    }
    private static void AddItem(IncrementalHash h,ReceiptItem? item)
    {
        AddInt(h,item is null?0:1);if(item is null)return;
        AddText(h,item.Name);AddText(h,item.NameRaw);AddDouble(h,item.Quantity);AddDouble(h,item.Price);AddDouble(h,item.Total);
    }
    private static string Hex(byte[] b)=>Convert.ToHexString(b).ToLowerInvariant();
    private static void AddInt(IncrementalHash h,int n){Span<byte> b=stackalloc byte[4];BinaryPrimitives.WriteInt32LittleEndian(b,n);h.AppendData(b);}
    private static void AddDouble(IncrementalHash h,double n){Span<byte> b=stackalloc byte[8];BinaryPrimitives.WriteInt64LittleEndian(b,BitConverter.DoubleToInt64Bits(n));h.AppendData(b);}
    private static void AddText(IncrementalHash h,string s){var b=Encoding.UTF8.GetBytes(s);AddInt(h,b.Length);h.AppendData(b);}
    private static string FindFixtureRoot()
    {
        var path=Environment.GetEnvironmentVariable("AFI_FIXTURES_DIR");if(!string.IsNullOrWhiteSpace(path))return Path.GetFullPath(path);
        for(var dir=new DirectoryInfo(AppContext.BaseDirectory);dir is not null;dir=dir.Parent)
        {var candidate=Path.Combine(dir.FullName,"tests","ocr","fixtures_private");if(File.Exists(Path.Combine(candidate,"manifest.json")))return candidate;}
        throw new DirectoryNotFoundException("Private schema-2 fixtures not found.");
    }
}
