using System;
using System.IO;
using System.Text;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using UnityEngine;

// 파일 저장소 하나. Managers.Save로 접근한다.
//
//  하는 일: 객체 ↔ JSON 파일 (안전 저장 · .bak 복구 · 스레드 풀)
//  안 하는 일: 무엇을 저장하는지 모른다 — 세이브 내용 · 슬롯 규칙은 게임 쪽(Session/)이 정한다
//   → Core가 게임 데이터 타입을 몰라야 Core를 다른 게임에 그대로 쓸 수 있다
//
//  - 파일 이름은 부르는 쪽이 정한다
//  - 본 파일이 없거나 깨졌으면 .bak으로 복구
//  - 암호화는 아직 없음. 자리만 Encode/Decode로 남김 (지금은 그대로 통과)
//
//  안전 저장 순서 (쓰다가 꺼져도 둘 중 하나는 멀쩡하게)
//   1. 새 내용을 name.tmp에 쓴다
//   2. File.Replace(tmp → name, 옛 name → name.bak) — 한 번에 바꿔치기
//      (처음 저장이라 name이 없으면 File.Move)
//   3. 실패하면 tmp만 지운다 → 옛 name은 그대로
public class SaveStore
{
    const string FolderName = "Saves";
    const string TmpExt = ".tmp";
    const string BakExt = ".bak";

    static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
    {
        Formatting = Formatting.Indented,              // 사람이 열어 볼 수 있게 (파일이 작음)
        NullValueHandling = NullValueHandling.Ignore,
        Converters = { new StringEnumConverter() },    // enum을 숫자 대신 이름으로 → 순서가 바뀌어도 안 깨짐
    };

    string _folder;

    // 부팅 ①단계 (동기). persistentDataPath는 메인 스레드에서만 읽을 수 있다 → 여기서 한 번 잡아 둔다
    public void Init()
    {
        _folder = Path.Combine(Application.persistentDataPath, FolderName);
        Directory.CreateDirectory(_folder);
    }

    public string Folder => _folder;

    // 본 파일이나 .bak 중 하나라도 있으면 true
    public bool Exists(string fileName)
    {
        string path = PathOf(fileName);
        return File.Exists(path) || File.Exists(path + BakExt);
    }

    // 저장. 반환 false = 실패 (옛 파일은 그대로 남아 있음)
    public async UniTask<bool> SaveAsync<T>(string fileName, T data)
    {
        string path = PathOf(fileName);
        string tmp = path + TmpExt;
        string bak = path + BakExt;

        try
        {
            // 직렬화 · 쓰기는 스레드 풀에서 (파일 IO로 프레임이 멈추지 않게).
            //  data는 이 사이에 바꾸면 안 된다 — 부르는 쪽이 저장이 끝날 때까지 기다린다
            await UniTask.RunOnThreadPool(() =>
            {
                string json = JsonConvert.SerializeObject(data, JsonSettings);
                File.WriteAllBytes(tmp, Encode(Encoding.UTF8.GetBytes(json)));

                if (File.Exists(path)) File.Replace(tmp, path, bak, true);
                else File.Move(tmp, path);
            });
            return true;
        }
        catch (Exception e)
        {
            GameLog.LogError($"[Save] 저장 실패 {fileName}: {e.Message}");
            TryDelete(tmp);
            return false;
        }
    }

    // 읽기. 본 파일이 없거나 깨졌으면 .bak, 그것도 없으면 default (null)
    public async UniTask<T> LoadAsync<T>(string fileName)
    {
        string path = PathOf(fileName);
        string bak = path + BakExt;

        (bool ok, T data) = await ReadAsync<T>(path);
        if (ok) return data;

        (ok, data) = await ReadAsync<T>(bak);
        if (!ok) return default;

        // .bak으로 살렸으면 본 파일 자리에 되돌려 둔다 (다음 읽기는 바로)
        GameLog.LogWarning($"[Save] {fileName} 대신 .bak으로 복구");
        try { File.Copy(bak, path, true); }
        catch (Exception e) { GameLog.LogWarning($"[Save] .bak 되돌리기 실패 {fileName}: {e.Message}"); }
        return data;
    }

    // 본 파일 · .bak · .tmp 전부 지우기
    public void Delete(string fileName)
    {
        string path = PathOf(fileName);
        TryDelete(path);
        TryDelete(path + BakExt);
        TryDelete(path + TmpExt);
    }

    // ok = 파일이 있고 읽혔다. 없으면 조용히 false, 깨졌으면 경고 후 false
    async UniTask<(bool ok, T data)> ReadAsync<T>(string path)
    {
        if (!File.Exists(path)) return (false, default);

        try
        {
            T data = await UniTask.RunOnThreadPool(() =>
            {
                string json = Encoding.UTF8.GetString(Decode(File.ReadAllBytes(path)));
                return JsonConvert.DeserializeObject<T>(json, JsonSettings);
            });
            return (data != null, data);
        }
        catch (Exception e)
        {
            GameLog.LogWarning($"[Save] 읽기 실패 {Path.GetFileName(path)}: {e.Message}");
            return (false, default);
        }
    }

    // 암호화 자리. 지금은 그대로 통과 — 넣게 되면 이 두 함수만 바꾼다 (저장 · 읽기 흐름은 그대로)
    static byte[] Encode(byte[] plain) => plain;
    static byte[] Decode(byte[] stored) => stored;

    // 저장 폴더 안의 전체 경로
    string PathOf(string fileName) => Path.Combine(_folder, fileName);

    // 있으면 지우기. 실패해도 경고만 (저장 흐름을 멈추지 않게)
    static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception e) { GameLog.LogWarning($"[Save] 지우기 실패 {Path.GetFileName(path)}: {e.Message}"); }
    }
}
