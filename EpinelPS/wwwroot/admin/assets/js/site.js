// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// EpinelPS管理控制台API通用工具函数

function runCmd(cmdName, cb, p1, p2)
{
    fetch("/adminapi/RunCmd", {
        method: "POST",
        body: JSON.stringify({
          cmdName: cmdName,
          p1: p1,
          p2: p2
        }),
        headers: {
          "Content-type": "application/json; charset=UTF-8",
        }
      })
      .then((response) => response.json())
  .then((json) => cb(json)).catch((error) => {
    console.error("命令执行失败:", error);
    gmSay("操作失败: " + error.message, "error");
  });
}

function runSimpleCmd(cmdName, p1, p2)
{
  runCmd(cmdName, function(json){
    if (json.ok)
      gmSay(i18n.t("gm.done"), "success");
    else
      gmSay(i18n.t("gm.failed") + json.error, "error");
  }, p1, p2);
}

function runSimpleCmdWithPr(cmdName, p1, p2Title)
{
  let p2 = prompt(p2Title);
  if (p2 === undefined || p2 == null || p2 == "") return;
  runSimpleCmd(cmdName, p1, p2);
}

// Message in the corner of the page; falls back to a pop-up where the page has none
function gmSay(text, type)
{
  if (typeof showNotification === "function") showNotification(text, type);
  else alert(text);
}
